using System.Globalization;
using System.Text.Json;

using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.AssetScope.WhoisWatchGuard.Lookup;

/// <summary>Fields read from one RDAP domain object. Only values the server actually published; nothing defaulted.</summary>
internal sealed record RdapDomain(
    string Registrar,
    string? RegistrarIanaId,
    DateTimeOffset? RegisteredAt,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset? ExpiresAt,
    IReadOnlyList<string> StatusCodes,
    IReadOnlyList<string> NameServers,
    bool? PrivacyEnabled,
    bool? DnssecSigned,
    Uri? RegistrarRdapLink);

/// <summary>
/// Strict RDAP (RFC 9083) reader. The object must be a domain whose ldhName equals the domain we asked for –
/// a response about any other name is rejected, so a wrong or poisoned answer can never be stored.
/// </summary>
internal static class RdapParser
{
    private const int MaxEntityDepth = 3;

    private static readonly string[] PrivacyWords =
    [
        "redacted", "privacy", "private", "proxy", "withheld", "not disclosed", "protected", "data protected",
        "domains by proxy", "whoisguard", "contact privacy", "identity protection", "gdpr", "statutory masking",
    ];

    public static bool TryParse(ReadOnlySpan<byte> json, string expectedDomain, out RdapDomain? domain)
    {
        domain = null;
        try
        {
            var reader = new Utf8JsonReader(json, new JsonReaderOptions { MaxDepth = 32 });
            using var document = JsonDocument.ParseValue(ref reader);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !string.Equals(Text(root, "objectClassName"), "domain", StringComparison.OrdinalIgnoreCase)
                || !DomainName.TryNormalize(Text(root, "ldhName"), out var ldhName)
                || !string.Equals(ldhName, expectedDomain, StringComparison.Ordinal))
            {
                return false;
            }

            DateTimeOffset? registered = null, updated = null, expires = null;
            if (root.TryGetProperty("events", out var events) && events.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in events.EnumerateArray())
                {
                    var action = Text(item, "eventAction")?.ToLowerInvariant();
                    var date = Date(Text(item, "eventDate"));
                    switch (action)
                    {
                        case "registration":
                            registered ??= date;
                            break;
                        case "expiration":
                            expires ??= date;
                            break;
                        case "last changed":
                            updated ??= date;
                            break;
                    }
                }
            }

            var statuses = new List<string>();
            if (root.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in status.EnumerateArray().Take(20))
                {
                    if (item.ValueKind == JsonValueKind.String && ToEppCode(item.GetString()) is { } code)
                    {
                        statuses.Add(code);
                    }
                }
            }

            var nameServers = new List<string>();
            if (root.TryGetProperty("nameservers", out var servers) && servers.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in servers.EnumerateArray().Take(20))
                {
                    if (DomainName.TryNormalize(Text(item, "ldhName"), out var ns))
                    {
                        nameServers.Add(ns);
                    }
                }
            }

            bool? signed = null;
            if (root.TryGetProperty("secureDNS", out var secure) && secure.ValueKind == JsonValueKind.Object
                && secure.TryGetProperty("delegationSigned", out var delegationSigned)
                && delegationSigned.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                signed = delegationSigned.GetBoolean();
            }

            string? registrar = null, ianaId = null;
            Uri? registrarLink = null;
            bool? privacy = null;
            if (root.TryGetProperty("entities", out var entities) && entities.ValueKind == JsonValueKind.Array)
            {
                ReadEntities(entities, 0, ref registrar, ref ianaId, ref registrarLink, ref privacy);
            }

            // RFC 9537 "redacted" member: registrant fields removed by policy.
            if (privacy is null && root.TryGetProperty("redacted", out var redacted) && redacted.ValueKind == JsonValueKind.Array
                && redacted.EnumerateArray().Take(50).Any(RedactsRegistrant))
            {
                privacy = true;
            }

            // Remarks such as "REDACTED FOR PRIVACY" at domain level.
            if (privacy is null && HasPrivacyRemark(root))
            {
                privacy = true;
            }

            registrarLink ??= RelatedRdapLink(root);

            domain = new RdapDomain(
                OutboundSafety.CleanText(registrar, WhoisRecord.RegistrarMaxLength) ?? string.Empty,
                ianaId,
                registered,
                updated,
                expires,
                statuses.Distinct(StringComparer.Ordinal).ToList(),
                nameServers.Distinct(StringComparer.Ordinal).ToList(),
                privacy,
                signed,
                registrarLink);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>RDAP status ("client transfer prohibited") → EPP code ("clientTransferProhibited"); "active" → "ok".</summary>
    internal static string? ToEppCode(string? rdapStatus)
    {
        if (string.IsNullOrWhiteSpace(rdapStatus) || rdapStatus.Length > 60)
        {
            return null;
        }

        var words = rdapStatus.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || words.Any(w => !w.All(char.IsAsciiLetter)))
        {
            return null;
        }

        if (words is ["active"])
        {
            return "ok";
        }

        return words[0] + string.Concat(words.Skip(1).Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
    }

    private static void ReadEntities(JsonElement entities, int depth, ref string? registrar, ref string? ianaId, ref Uri? registrarLink, ref bool? privacy)
    {
        if (depth > MaxEntityDepth)
        {
            return;
        }

        foreach (var entity in entities.EnumerateArray().Take(30))
        {
            if (entity.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var roles = entity.TryGetProperty("roles", out var roleList) && roleList.ValueKind == JsonValueKind.Array
                ? roleList.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.String).Select(r => r.GetString()!.ToLowerInvariant()).ToList()
                : [];

            if (roles.Contains("registrar") && registrar is null)
            {
                registrar = VcardText(entity, "fn") ?? VcardText(entity, "org");
                if (entity.TryGetProperty("publicIds", out var ids) && ids.ValueKind == JsonValueKind.Array)
                {
                    foreach (var id in ids.EnumerateArray())
                    {
                        var identifier = Text(id, "identifier");
                        if (Contains(Text(id, "type"), "iana") && identifier is { Length: > 0 and <= 20 } && identifier.All(char.IsAsciiDigit))
                        {
                            ianaId = identifier;
                        }
                    }
                }

                registrarLink ??= RelatedRdapLink(entity);
            }

            if (roles.Contains("registrant") && privacy is null)
            {
                var name = VcardText(entity, "fn");
                var organisation = VcardText(entity, "org");
                if (HasPrivacyRemark(entity) || IsPrivacyText(name) || IsPrivacyText(organisation))
                {
                    privacy = true;
                }
                else if (!string.IsNullOrWhiteSpace(name) || !string.IsNullOrWhiteSpace(organisation))
                {
                    // Real registrant data is published: privacy is off (proven by the data itself).
                    privacy = false;
                }
            }

            if (entity.TryGetProperty("entities", out var nested) && nested.ValueKind == JsonValueKind.Array)
            {
                ReadEntities(nested, depth + 1, ref registrar, ref ianaId, ref registrarLink, ref privacy);
            }
        }
    }

    /// <summary>Value of one vCard property in a jCard ["vcard", [[name, params, type, value], …]].</summary>
    private static string? VcardText(JsonElement entity, string property)
    {
        if (!entity.TryGetProperty("vcardArray", out var vcard) || vcard.ValueKind != JsonValueKind.Array || vcard.GetArrayLength() < 2)
        {
            return null;
        }

        var properties = vcard[1];
        if (properties.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var item in properties.EnumerateArray().Take(50))
        {
            if (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() >= 4
                && item[0].ValueKind == JsonValueKind.String
                && string.Equals(item[0].GetString(), property, StringComparison.OrdinalIgnoreCase))
            {
                var value = item[3];
                var text = value.ValueKind switch
                {
                    JsonValueKind.String => value.GetString(),
                    JsonValueKind.Array when value.GetArrayLength() > 0 && value[0].ValueKind == JsonValueKind.String => value[0].GetString(),
                    _ => null,
                };
                return OutboundSafety.CleanText(text, 200);
            }
        }

        return null;
    }

    private static bool HasPrivacyRemark(JsonElement element)
    {
        if (!element.TryGetProperty("remarks", out var remarks) || remarks.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var remark in remarks.EnumerateArray().Take(20))
        {
            if (IsPrivacyText(Text(remark, "title")))
            {
                return true;
            }

            if (remark.TryGetProperty("description", out var description) && description.ValueKind == JsonValueKind.Array
                && description.EnumerateArray().Take(10).Any(d => d.ValueKind == JsonValueKind.String && Contains(d.GetString(), "redacted for privacy")))
            {
                return true;
            }
        }

        return false;
    }

    private static Uri? RelatedRdapLink(JsonElement element)
    {
        if (!element.TryGetProperty("links", out var links) || links.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var link in links.EnumerateArray().Take(20))
        {
            if (string.Equals(Text(link, "rel"), "related", StringComparison.OrdinalIgnoreCase)
                && Contains(Text(link, "type"), "application/rdap+json")
                && Uri.TryCreate(Text(link, "href"), UriKind.Absolute, out var href)
                && href.Scheme == Uri.UriSchemeHttps
                && href.IsDefaultPort
                && href.HostNameType == UriHostNameType.Dns
                && string.IsNullOrEmpty(href.UserInfo))
            {
                return href;
            }
        }

        return null;
    }

    internal static bool IsPrivacyText(string? text) =>
        !string.IsNullOrWhiteSpace(text) && PrivacyWords.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>RFC 9537 entry such as {"name": {"type": "Registrant Name"}, "method": "removal"}.</summary>
    private static bool RedactsRegistrant(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object || !entry.TryGetProperty("name", out var name))
        {
            return false;
        }

        return name.ValueKind switch
        {
            JsonValueKind.String => Contains(name.GetString(), "registrant"),
            JsonValueKind.Object => Contains(Text(name, "type"), "registrant") || Contains(Text(name, "description"), "registrant"),
            _ => false,
        };
    }

    private static bool Contains(string? text, string word) => text?.Contains(word, StringComparison.OrdinalIgnoreCase) == true;

    private static string? Text(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>RFC 3339 dates only; anything else is "not published", never guessed.</summary>
    internal static DateTimeOffset? Date(string? text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var value)
        && value.Year is > 1980 and < 2200
            ? value
            : null;
}
