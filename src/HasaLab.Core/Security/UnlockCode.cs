using System.Security.Cryptography;
using System.Text;

namespace HasaLab.Core.Security;

/// <summary>
/// §9.3 fail-safe 3: the teacher's offline unlock code. An 8-digit code that changes every 5 minutes, derived from the lab
/// secret like a TOTP (RFC 6238 with HMAC-SHA256), so a locked-down student PC can be released by typing it even when the
/// network is down. HASA Console shows the current code; HASA Guard on each student PC checks it with the same secret.
/// </summary>
public static class UnlockCode
{
    public static readonly TimeSpan Step = TimeSpan.FromMinutes(5);
    public const int Digits = 8;
    public const int SecretBytes = 20;

    /// <summary>The code for the time step containing <paramref name="time"/>.</summary>
    public static string At(ReadOnlySpan<byte> secret, DateTimeOffset time) => ForStep(secret, StepOf(time));

    /// <summary>How long the current code stays the one shown.</summary>
    public static TimeSpan ValidFor(DateTimeOffset now) => Step - TimeSpan.FromTicks((now.ToUnixTimeMilliseconds() * TimeSpan.TicksPerMillisecond) % Step.Ticks);

    /// <summary>
    /// Accepts the code of the current step and of the steps either side (a PC clock a few minutes off, or a code read
    /// just before it changed). Spaces and dashes are ignored.
    /// </summary>
    public static bool Verify(ReadOnlySpan<byte> secret, string? code, DateTimeOffset now, int window = 1)
    {
        var digits = new string((code ?? "").Where(char.IsAsciiDigit).ToArray());
        if (digits.Length != Digits || secret.Length == 0) return false;
        var given = Encoding.ASCII.GetBytes(digits);
        var step = StepOf(now);
        var ok = false;
        for (var i = -window; i <= window; i++)
            ok |= CryptographicOperations.FixedTimeEquals(given, Encoding.ASCII.GetBytes(ForStep(secret, step + i)));
        return ok;
    }

    /// <summary>"1234 5678": easier to read out to a class.</summary>
    public static string Format(string code) => code.Length == Digits ? $"{code[..4]} {code[4..]}" : code;

    public static byte[] NewSecret() => RandomNumberGenerator.GetBytes(SecretBytes);

    private static long StepOf(DateTimeOffset time) => time.ToUnixTimeSeconds() / (long)Step.TotalSeconds;

    private static string ForStep(ReadOnlySpan<byte> secret, long step)
    {
        Span<byte> counter = stackalloc byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counter, step);
        Span<byte> hash = stackalloc byte[32];
        HMACSHA256.HashData(secret, counter, hash);
        var offset = hash[^1] & 0x0F;
        var value = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (value % 100_000_000).ToString("D8");
    }
}

/// <summary>
/// The lab secret as people type it (installer <c>LABSECRET=</c>, HASA Console): Base32 (A–Z, 2–7), in groups of four,
/// case and spaces ignored.
/// </summary>
public static class LabSecretText
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string Encode(ReadOnlySpan<byte> secret)
    {
        var text = new StringBuilder();
        int buffer = 0, bits = 0;
        foreach (var b in secret)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                text.Append(Alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }
        if (bits > 0) text.Append(Alphabet[(buffer << (5 - bits)) & 31]);
        return string.Join("-", text.ToString().Chunk(4).Select(c => new string(c)));
    }

    /// <summary>The secret, or null when the text isn't a valid lab secret.</summary>
    public static byte[]? Decode(string? text)
    {
        var clean = new string((text ?? "").ToUpperInvariant().Where(c => c is not (' ' or '-')).ToArray());
        if (clean.Length == 0) return null;
        var bytes = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in clean)
        {
            var value = Alphabet.IndexOf(c);
            if (value < 0) return null;
            buffer = (buffer << 5) | value;
            bits += 5;
            if (bits >= 8)
            {
                bytes.Add((byte)(buffer >> (bits - 8)));
                bits -= 8;
            }
        }
        return bytes.Count >= 10 ? [.. bytes] : null;
    }
}
