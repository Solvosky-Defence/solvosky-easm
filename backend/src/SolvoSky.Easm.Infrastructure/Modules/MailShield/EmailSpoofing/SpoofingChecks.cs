using System.Globalization;
using System.Security.Cryptography;

using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.MailShield.EmailSpoofing;

/// <summary>Looks up TXT records (both resolvers must agree); injected so the checks can be unit-tested.</summary>
internal delegate Task<TextLookup> TextLookupFn(string name, CancellationToken cancellationToken);

internal sealed record SpfResult(string Status, string Tone, string? Record, IReadOnlyList<string> Includes, int Lookups, bool Enforces, bool Unverified, IReadOnlyList<string> Notes);

internal sealed record DmarcResult(string Status, string Tone, string? Record, string? Policy, int Percent, string? SubdomainPolicy, string? Reports, bool Enforces, bool Unverified);

internal sealed record DkimKey(string Selector, string? Target, string Record, string Status, int? Bits);

internal sealed record DkimResult(string Status, string Tone, IReadOnlyList<DkimKey> Keys);

/// <summary>
/// SPF (RFC 7208): the published record, its "all" policy and the number of DNS-dependent terms in the whole chain
/// (include, a, mx, ptr, exists, redirect; more than 10 is a permanent error and SPF then fails for everybody).
/// </summary>
internal static class SpfCheck
{
    public const int LookupLimit = 10;
    private const int MaxRecordsFetched = 25;

    public static async Task<SpfResult> RunAsync(string domain, TextLookupFn lookup, CancellationToken cancellationToken)
    {
        var top = await lookup(domain, cancellationToken).ConfigureAwait(false);
        if (top.Kind == RecordLookupKind.Unconfirmed)
        {
            return new SpfResult("Unverified", Tone.Neutral, null, [], 0, false, true, []);
        }

        var records = MailText.WithVersion(top.Records, "v=spf1");
        if (records.Count == 0)
        {
            return new SpfResult("Missing", Tone.Bad, null, [], 0, false, false, ["No SPF record is published."]);
        }

        if (records.Count > 1)
        {
            return new SpfResult("Multiple records", Tone.Bad, string.Join(" | ", records), [], 0, false, false, ["More than one SPF record: receivers treat this as an error."]);
        }

        var record = records[0];
        var includes = new List<string>();
        var notes = new List<string>();
        var state = new Walk();
        await WalkAsync(record, domain, lookup, state, includes, notes, depth: 0, cancellationToken).ConfigureAwait(false);

        var all = AllQualifier(record) ?? state.RedirectAll;
        var (status, tone, enforces) = state.Lookups > LookupLimit
            ? ("Too many lookups", Tone.Bad, false)
            : all switch
            {
                '-' => ("Hard fail", Tone.Good, true),
                '~' => ("Soft fail", Tone.Warn, true),
                '?' => ("Neutral", Tone.Warn, false),
                '+' => ("Allows all", Tone.Bad, false),
                _ => ("No all mechanism", Tone.Warn, false),
            };

        return new SpfResult(status, tone, record, includes, state.Lookups, enforces, state.Unverified, notes);
    }

    private sealed class Walk
    {
        public int Lookups { get; set; }

        public int Fetched { get; set; }

        public char? RedirectAll { get; set; }

        public bool Unverified { get; set; }
    }

    private static async Task WalkAsync(string record, string domain, TextLookupFn lookup, Walk state, List<string> includes, List<string> notes, int depth, CancellationToken cancellationToken)
    {
        foreach (var raw in record.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1))
        {
            var term = raw.TrimStart('+', '-', '~', '?').ToLowerInvariant();
            string? next = null;
            if (term.StartsWith("include:", StringComparison.Ordinal))
            {
                state.Lookups++;
                next = term[8..];
                if (depth == 0)
                {
                    includes.Add(next);
                }
            }
            else if (term.StartsWith("redirect=", StringComparison.Ordinal))
            {
                state.Lookups++;
                next = term[9..];
            }
            else if (term is "a" or "mx" || term.StartsWith("a:", StringComparison.Ordinal) || term.StartsWith("a/", StringComparison.Ordinal)
                || term.StartsWith("mx:", StringComparison.Ordinal) || term.StartsWith("mx/", StringComparison.Ordinal)
                || term.StartsWith("exists:", StringComparison.Ordinal))
            {
                state.Lookups++;
            }
            else if (term == "ptr" || term.StartsWith("ptr:", StringComparison.Ordinal))
            {
                state.Lookups++;
                if (!notes.Contains("Uses the deprecated ptr mechanism."))
                {
                    notes.Add("Uses the deprecated ptr mechanism.");
                }
            }

            if (next is null || next.Contains('%', StringComparison.Ordinal) || depth >= LookupLimit || state.Fetched >= MaxRecordsFetched)
            {
                continue; // macros are not expanded; the depth and fetch limits keep loops bounded
            }

            state.Fetched++;
            var child = await lookup(next, cancellationToken).ConfigureAwait(false);
            if (child.Kind == RecordLookupKind.Unconfirmed)
            {
                state.Unverified = true;
                continue;
            }

            var childRecord = MailText.WithVersion(child.Records, "v=spf1").FirstOrDefault();
            if (childRecord is null)
            {
                notes.Add($"{next} has no SPF record (permanent error for the include).");
                continue;
            }

            if (term.StartsWith("redirect=", StringComparison.Ordinal))
            {
                state.RedirectAll = AllQualifier(childRecord);
            }

            await WalkAsync(childRecord, next, lookup, state, includes, notes, depth + 1, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Qualifier of the "all" mechanism ('+' when written without one), or null when there is none.</summary>
    internal static char? AllQualifier(string record)
    {
        foreach (var raw in record.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var term = raw.ToLowerInvariant();
            if (term == "all")
            {
                return '+';
            }

            if (term.Length == 4 && term[1..] == "all" && term[0] is '+' or '-' or '~' or '?')
            {
                return term[0];
            }
        }

        return null;
    }
}

/// <summary>DMARC (RFC 7489) at _dmarc.domain: policy, percentage, subdomain policy and reporting.</summary>
internal static class DmarcCheck
{
    public static async Task<DmarcResult> RunAsync(string domain, TextLookupFn lookup, CancellationToken cancellationToken)
    {
        var found = await lookup("_dmarc." + domain, cancellationToken).ConfigureAwait(false);
        if (found.Kind == RecordLookupKind.Unconfirmed)
        {
            return new DmarcResult("Unverified", Tone.Neutral, null, null, 100, null, null, false, true);
        }

        var records = MailText.WithVersion(found.Records, "v=DMARC1");
        if (records.Count == 0)
        {
            return new DmarcResult("Missing", Tone.Bad, null, null, 100, null, null, false, false);
        }

        if (records.Count > 1)
        {
            return new DmarcResult("Multiple records", Tone.Bad, string.Join(" | ", records), null, 100, null, null, false, false);
        }

        return Evaluate(records[0]);
    }

    internal static DmarcResult Evaluate(string record)
    {
        var tags = MailText.Tags(record);
        var policy = tags.GetValueOrDefault("p")?.ToLowerInvariant();
        var percent = tags.TryGetValue("pct", out var pct) && int.TryParse(pct, NumberStyles.None, CultureInfo.InvariantCulture, out var p) ? Math.Clamp(p, 0, 100) : 100;
        var sub = tags.GetValueOrDefault("sp")?.ToLowerInvariant();
        var reports = tags.GetValueOrDefault("rua");
        if (policy is not ("none" or "quarantine" or "reject"))
        {
            return new DmarcResult("Invalid", Tone.Bad, record, policy, percent, sub, reports, false, false);
        }

        var enforces = policy is "quarantine" or "reject" && percent == 100 && sub is null or "quarantine" or "reject";
        var label = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(policy) + (percent < 100 && policy != "none" ? $" ({percent}%)" : string.Empty);
        var tone = policy == "none" ? Tone.Warn : enforces ? Tone.Good : Tone.Warn;
        return new DmarcResult(label, tone, record, policy, percent, sub, reports, enforces, false);
    }
}

/// <summary>
/// DKIM (RFC 6376): public keys at selector._domainkey.domain for the common selectors of the large mail services.
/// A missing key at these selectors is not proof that DKIM is absent (the real selector may be custom).
/// </summary>
internal static class DkimCheck
{
    public static readonly string[] CommonSelectors =
    [
        "selector1", "selector2", "google", "default", "dkim", "mail", "k1", "k2", "k3", "s1", "s2", "key1", "key2",
        "smtp", "mx", "email", "mandrill", "mailjet", "zoho", "zmail", "protonmail", "protonmail2", "protonmail3",
        "fm1", "fm2", "fm3", "sig1", "everlytickey1", "everlytickey2", "cm", "pm", "mxvault", "dkim1", "dkim2",
    ];

    public static async Task<DkimResult> RunAsync(string domain, TextLookupFn lookup, CancellationToken cancellationToken)
    {
        var keys = new List<DkimKey>();
        foreach (var selector in CommonSelectors)
        {
            var name = $"{selector}._domainkey.{domain}";
            var found = await lookup(name, cancellationToken).ConfigureAwait(false);
            var record = found.Kind == RecordLookupKind.Found
                ? found.Records.FirstOrDefault(r => r.Contains("p=", StringComparison.OrdinalIgnoreCase) || r.Contains("v=DKIM1", StringComparison.OrdinalIgnoreCase))
                : null;
            if (record is not null)
            {
                keys.Add(Describe(selector, found.CnameChain.Count > 0 ? found.CnameChain[^1] : null, record));
            }
        }

        var usable = keys.Where(k => k.Status is "Found" or "Test mode").ToList();
        var (status, tone) = usable.Count > 0
            ? usable.All(k => k.Bits is > 0 and < 1024) ? ("Weak key", Tone.Warn) : ("Key published", Tone.Good)
            : keys.Count > 0 ? ("Revoked", Tone.Warn) : ("Not found", Tone.Warn);
        return new DkimResult(status, tone, keys);
    }

    internal static DkimKey Describe(string selector, string? target, string record)
    {
        var tags = MailText.Tags(record);
        var key = tags.GetValueOrDefault("p") ?? string.Empty;
        if (key.Length == 0)
        {
            return new DkimKey(selector, target, record, "Revoked", null);
        }

        int? bits = null;
        if (!string.Equals(tags.GetValueOrDefault("k"), "ed25519", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                using var rsa = RSA.Create();
                rsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key.Replace(" ", string.Empty, StringComparison.Ordinal)), out _);
                bits = rsa.KeySize;
            }
            catch (Exception exception) when (exception is FormatException or CryptographicException)
            {
                return new DkimKey(selector, target, record, "Invalid key", null);
            }
        }

        var testing = tags.TryGetValue("t", out var flags) && flags.Split(':').Any(f => f.Trim() == "y");
        return new DkimKey(selector, target, record, testing ? "Test mode" : "Found", bits);
    }
}
