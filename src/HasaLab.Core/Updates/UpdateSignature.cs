using System.Security.Cryptography;

namespace HasaLab.Core.Updates;

/// <summary>
/// Publisher signatures for update feeds (§18.3). The SHA-256 in the manifest only proves the package matches the
/// manifest; this proves the manifest came from the publisher. <c>manifest.json.sig</c> holds an ECDSA P-256 /
/// SHA-256 signature (IEEE P1363 <c>r‖s</c>, base64) over the exact bytes of <c>manifest.json</c>. The private key
/// stays on the publisher's PC (DPAPI-protected by <c>tools\Publish-StudentUpdate.ps1</c>), never in the feed.
/// A public key is the base64 of the 64-byte uncompressed point <c>X‖Y</c>.
/// </summary>
public static class UpdateSignature
{
    public const string FileSuffix = ".sig";

    /// <summary>True if <paramref name="signatureBase64"/> is a valid signature of <paramref name="manifest"/> by any trusted key.</summary>
    public static bool Verify(ReadOnlySpan<byte> manifest, string signatureBase64, IEnumerable<string> trustedPublicKeys)
    {
        byte[] signature;
        try
        {
            signature = Convert.FromBase64String(signatureBase64.Trim());
        }
        catch (FormatException)
        {
            return false;
        }
        if (signature.Length != 64) return false;

        foreach (var key in trustedPublicKeys)
        {
            using var ecdsa = TryImportPublicKey(key);
            if (ecdsa is not null && ecdsa.VerifyData(manifest, signature, HashAlgorithmName.SHA256)) return true;
        }
        return false;
    }

    public static ECDsa? TryImportPublicKey(string base64)
    {
        try
        {
            var point = Convert.FromBase64String(base64.Trim());
            if (point.Length != 64) return null;
            return ECDsa.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint { X = point[..32], Y = point[32..] },
            });
        }
        catch (Exception e) when (e is FormatException or CryptographicException)
        {
            return null;
        }
    }

    /// <summary>Signs a manifest (used by tests; publishing is done by the PowerShell script with the same format).</summary>
    public static string Sign(ReadOnlySpan<byte> manifest, ECDsa privateKey) =>
        Convert.ToBase64String(privateKey.SignData(manifest, HashAlgorithmName.SHA256));

    public static string ExportPublicKey(ECDsa key)
    {
        var q = key.ExportParameters(includePrivateParameters: false).Q;
        return Convert.ToBase64String([.. q.X!, .. q.Y!]);
    }

    /// <summary>
    /// The package must be a plain file name in the manifest's folder with a known installer type, so a manifest
    /// can't point the download at another server or path.
    /// </summary>
    public static bool IsSafePackageName(string package) =>
        !string.IsNullOrWhiteSpace(package)
        && package == Path.GetFileName(package)
        && package.IndexOfAny([.. Path.GetInvalidFileNameChars(), '/', '\\', ':']) < 0
        && package is not ("." or "..")
        && Path.GetExtension(package).ToLowerInvariant() is ".zip" or ".exe" or ".msi";
}
