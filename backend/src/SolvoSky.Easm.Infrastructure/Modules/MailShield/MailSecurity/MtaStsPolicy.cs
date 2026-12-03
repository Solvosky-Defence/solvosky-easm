namespace SolvoSky.Easm.Infrastructure.Modules.MailShield.MailSecurity;

/// <summary>An MTA-STS policy file (RFC 8461): "key: value" lines.</summary>
internal sealed record MtaStsPolicy(string? Version, string? Mode, IReadOnlyList<string> MxPatterns, long? MaxAge)
{
    public const int MaxBytes = 64 * 1024;

    public bool Valid => Version == "STSv1" && Mode is "enforce" or "testing" or "none" && MaxAge is >= 0 && (Mode == "none" || MxPatterns.Count > 0);

    public static MtaStsPolicy Parse(string text)
    {
        string? version = null, mode = null;
        long? maxAge = null;
        var mx = new List<string>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                continue;
            }

            var key = line[..colon].Trim().ToLowerInvariant();
            var value = line[(colon + 1)..].Trim();
            switch (key)
            {
                case "version": version ??= value; break;
                case "mode": mode ??= value.ToLowerInvariant(); break;
                case "max_age" when long.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var age): maxAge ??= age; break;
                case "mx" when value.Length is > 0 and <= 253 && mx.Count < 50: mx.Add(value.ToLowerInvariant().TrimEnd('.')); break;
            }
        }

        return new MtaStsPolicy(version, mode, mx, maxAge);
    }

    /// <summary>Whether an MX host is covered by the policy ("mail.example.com" or "*.example.com", one label).</summary>
    public bool Covers(string host)
    {
        var name = host.TrimEnd('.').ToLowerInvariant();
        foreach (var pattern in MxPatterns)
        {
            if (pattern.StartsWith("*.", StringComparison.Ordinal))
            {
                var suffix = pattern[1..];
                if (name.EndsWith(suffix, StringComparison.Ordinal) && name.Length > suffix.Length && !name[..^suffix.Length].Contains('.', StringComparison.Ordinal))
                {
                    return true;
                }
            }
            else if (name == pattern)
            {
                return true;
            }
        }

        return false;
    }
}
