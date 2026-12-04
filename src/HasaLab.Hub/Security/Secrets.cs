using System.Security.Cryptography;
using HasaLab.Core.Entities;
using HasaLab.Data;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Security;

/// <summary>Encrypts secrets kept in the AppSetting table (§14.2.2). DPAPI ties them to the Windows account running HASA Console.</summary>
public interface ISecretProtector
{
    byte[] Protect(byte[] plain);
    byte[] Unprotect(byte[] protectedData);
}

public sealed class DpapiSecretProtector : ISecretProtector
{
    private static readonly byte[] Entropy = "HASA Hub secret v1"u8.ToArray();

    public byte[] Protect(byte[] plain) => ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
    public byte[] Unprotect(byte[] protectedData) => ProtectedData.Unprotect(protectedData, Entropy, DataProtectionScope.CurrentUser);
}

/// <summary>
/// The JWT signing key: 256 random bits generated once per lab and stored DPAPI-encrypted in AppSetting
/// <c>Hub.JwtSigningKey</c> (§12.8). If it can't be decrypted (e.g. another Windows account), a new key is made;
/// existing tokens then simply stop working and users sign in again.
/// </summary>
public sealed class JwtKeyStore(IDbContextFactory<HasaLabDbContext> contexts, ISecretProtector protector)
{
    public const string SettingKey = "Hub.JwtSigningKey";
    private readonly Lazy<byte[]> _key = new(() => LoadOrCreate(contexts, protector));

    public byte[] Key => _key.Value;

    private static byte[] LoadOrCreate(IDbContextFactory<HasaLabDbContext> contexts, ISecretProtector protector)
    {
        using var db = contexts.CreateDbContext();
        var setting = db.AppSettings.Find(SettingKey);
        if (setting?.Value is { Length: > 0 } stored)
        {
            try
            {
                var key = protector.Unprotect(Convert.FromBase64String(stored));
                if (key.Length >= 32) return key;
            }
            catch (Exception e) when (e is CryptographicException or FormatException)
            {
                // Fall through: replace an unreadable key.
            }
        }

        var fresh = RandomNumberGenerator.GetBytes(32);
        var value = Convert.ToBase64String(protector.Protect(fresh));
        if (setting is null) db.AppSettings.Add(new AppSetting { Key = SettingKey, Value = value, IsSecret = true });
        else setting.Value = value;
        db.SaveChanges();
        return fresh;
    }
}

/// <summary>
/// §9.3 fail-safe 3: the lab secret behind the offline unlock codes. Made once per lab and stored DPAPI-encrypted in
/// AppSetting <c>Guard.LabSecret</c>; each student PC gets a copy when HASA Student is installed (<c>LABSECRET=</c>).
/// HASA Console shows the current code. If the stored secret can't be decrypted a new one is made and
/// <see cref="WasReplaced"/> says so, because the student PCs then need the new one.
/// </summary>
public sealed class LabSecretStore(IDbContextFactory<HasaLabDbContext> contexts, ISecretProtector protector)
{
    public const string SettingKey = "Guard.LabSecret";
    private readonly Lazy<(byte[] Secret, bool Replaced)> _secret = new(() => LoadOrCreate(contexts, protector));

    public byte[] Secret => _secret.Value.Secret;
    public bool WasReplaced => _secret.Value.Replaced;

    /// <summary>The current offline unlock code and how long it stays current.</summary>
    public (string Code, TimeSpan ValidFor) Current(DateTimeOffset now) =>
        (Core.Security.UnlockCode.At(Secret, now), Core.Security.UnlockCode.ValidFor(now));

    /// <summary>The secret as typed into the installer (<c>LABSECRET=…</c>) or <c>HasaGuard set-secret</c>.</summary>
    public string Text => Core.Security.LabSecretText.Encode(Secret);

    private static (byte[], bool) LoadOrCreate(IDbContextFactory<HasaLabDbContext> contexts, ISecretProtector protector)
    {
        using var db = contexts.CreateDbContext();
        var setting = db.AppSettings.Find(SettingKey);
        var replaced = false;
        if (setting?.Value is { Length: > 0 } stored)
        {
            try
            {
                var secret = protector.Unprotect(Convert.FromBase64String(stored));
                if (secret.Length >= 10) return (secret, false);
            }
            catch (Exception e) when (e is CryptographicException or FormatException)
            {
            }
            replaced = true;
        }
        var fresh = Core.Security.UnlockCode.NewSecret();
        var value = Convert.ToBase64String(protector.Protect(fresh));
        if (setting is null) db.AppSettings.Add(new AppSetting { Key = SettingKey, Value = value, IsSecret = true });
        else setting.Value = value;
        db.SaveChanges();
        return (fresh, replaced);
    }
}

/// <summary>Human-friendly random codes: no 0/O/1/I/L, so they read clearly on a projector.</summary>
public static class Codes
{
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string Generate(int length) => RandomNumberGenerator.GetString(Alphabet, length);

    /// <summary>6-digit Session PIN (FR-T-09).</summary>
    public static string Pin() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

    /// <summary>A temporary password after a teacher reset (FR-T-26): letters + digits, meets the password rule.</summary>
    public static string TemporaryPassword() => Generate(6).ToLowerInvariant() + RandomNumberGenerator.GetInt32(10, 100);
}
