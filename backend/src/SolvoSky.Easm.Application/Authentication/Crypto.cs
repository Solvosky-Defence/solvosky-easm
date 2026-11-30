using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SolvoSky.Easm.Application.Authentication;

/// <summary>
/// Time-based one-time passwords, RFC 6238 (HMAC-SHA1, 6 digits, 30-second steps) – the format used by Google and
/// Microsoft Authenticator. Verified against the RFC test vectors in unit tests.
/// </summary>
public static class Totp
{
    public const int Digits = 6;
    public const int StepSeconds = 30;
    public const int SecretBytes = 20;

    /// <summary>Accepted clock difference between server and phone: one step before or after (±30 s).</summary>
    public const int AllowedDriftSteps = 1;

    public static byte[] NewSecret() => RandomNumberGenerator.GetBytes(SecretBytes);

    public static long TimeStep(DateTimeOffset time) => time.ToUnixTimeSeconds() / StepSeconds;

    public static string ComputeCode(byte[] secret, long timeStep)
    {
        ArgumentNullException.ThrowIfNull(secret);

        Span<byte> counter = stackalloc byte[8];
        for (var i = 7; i >= 0; i--)
        {
            counter[i] = (byte)(timeStep & 0xFF);
            timeStep >>= 8;
        }

#pragma warning disable CA5350 // HMAC-SHA1 is mandated by RFC 6238 / authenticator apps; HMAC use is not affected by SHA-1 collisions.
        Span<byte> hash = stackalloc byte[20];
        HMACSHA1.HashData(secret, counter, hash);
#pragma warning restore CA5350

        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24)
            | (hash[offset + 1] << 16)
            | (hash[offset + 2] << 8)
            | hash[offset + 3];

        return (binary % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Checks <paramref name="code"/> for the current step ± drift in constant time per candidate.
    /// Returns the matching time step so the caller can reject its reuse (replay protection).
    /// </summary>
    public static bool TryVerify(byte[] secret, string? code, DateTimeOffset now, out long matchedStep)
    {
        matchedStep = 0;
        var normalised = (code ?? string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal);
        if (normalised.Length != Digits || !normalised.All(char.IsAsciiDigit))
        {
            return false;
        }

        var current = TimeStep(now);
        var found = false;
        for (var step = current - AllowedDriftSteps; step <= current + AllowedDriftSteps; step++)
        {
            var expected = ComputeCode(secret, step);
            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(normalised)) && !found)
            {
                matchedStep = step;
                found = true;
            }
        }

        return found;
    }

    /// <summary><c>otpauth://</c> URI shown as a QR code for authenticator apps.</summary>
    public static string BuildUri(string issuer, string accountName, byte[] secret) =>
        $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(accountName)}"
        + $"?secret={Base32.Encode(secret)}&issuer={Uri.EscapeDataString(issuer)}&algorithm=SHA1&digits={Digits}&period={StepSeconds}";
}

/// <summary>RFC 4648 Base32 without padding (authenticator secret format).</summary>
public static class Base32
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string Encode(ReadOnlySpan<byte> data)
    {
        var result = new StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = 0, bits = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                result.Append(Alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }

        if (bits > 0)
        {
            result.Append(Alphabet[(buffer << (5 - bits)) & 31]);
        }

        return result.ToString();
    }

    /// <summary>Groups of four for typing the key by hand ("ABCD EFGH …").</summary>
    public static string EncodeGrouped(ReadOnlySpan<byte> data)
    {
        var encoded = Encode(data);
        return string.Join(' ', Enumerable.Range(0, (encoded.Length + 3) / 4)
            .Select(i => encoded.Substring(i * 4, Math.Min(4, encoded.Length - (i * 4)))));
    }
}

/// <summary>Random tokens and their storage hashes. Tokens are never stored or logged in readable form.</summary>
public static class SecureTokens
{
    /// <summary>256-bit random token, base64url (refresh tokens, CSRF tokens).</summary>
    public static string NewToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>SHA-256 (hex) – enough for 256-bit random tokens, which cannot be guessed or brute-forced.</summary>
    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

/// <summary>
/// MFA recovery codes (SEC-AUTH-05): 10 codes of 16 Base32 characters (80 bits each) shown once as XXXX-XXXX-XXXX-XXXX.
/// Their entropy makes a fast SHA-256 hash safe to store.
/// </summary>
public static class RecoveryCodes
{
    public const int Count = 10;
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static IReadOnlyList<string> Generate()
    {
        return Enumerable.Range(0, Count)
            .Select(_ =>
            {
                var raw = RandomNumberGenerator.GetItems<char>(Alphabet, 16);
                return $"{new string(raw, 0, 4)}-{new string(raw, 4, 4)}-{new string(raw, 8, 4)}-{new string(raw, 12, 4)}";
            })
            .ToList();
    }

    public static string Normalise(string? code) =>
        new((code ?? string.Empty).Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    public static string Hash(string code) => SecureTokens.Hash("recovery:" + Normalise(code));
}