using System.Net;
using System.Text.Json;

using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Settings;
using SolvoSky.Easm.Infrastructure.Modules.RepuTrac.IpReputation;
using SolvoSky.Easm.Infrastructure.Notifications;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.Infrastructure.Settings;

/// <summary>
/// Key status and connection tests for the Providers &amp; e-mail tab. Fixed hosts over HTTPS only; keys go in a request
/// header (Spamhaus: in the DNS name, as its service requires) and never into an answer, log or exception. Reads the
/// API's own configuration: when the Worker runs on another server, give both the same <c>Scanning</c> keys.
/// </summary>
internal sealed class Integrations(
    IHttpClientFactory httpClients,
    IOptions<ScanningOptions> scanning,
    IOptions<EmailOptions> email) : IIntegrations
{
    public const string HttpClientName = "provider-test";
    public const string AbuseIpDb = "abuseipdb";
    public const string Spamhaus = "spamhaus";
    public const string AbuseCh = "abusech";
    public const string Brevo = "brevo";
    private const int MaxBytes = 256 * 1024;

    private static readonly IntegrationTestResult Connected = new(true, "Connected. The key works.");
    private static readonly IntegrationTestResult Rejected = new(false, "The provider rejected the key. Check it in your account with the provider.");
    private static readonly IntegrationTestResult Limited = new(false, "The key works, but today's limit is used up. Try again later.");
    private static readonly IntegrationTestResult Unreachable = new(false, "The provider gave no usable answer. Try again in a few minutes.");

    public IReadOnlyList<ProviderDto> Providers =>
    [
        new(AbuseIpDb, "AbuseIPDB", "RepuTrac, IP Reputation: abuse score of an address", "Scanning__AbuseIpDbKey", Key(scanning.Value.AbuseIpDbKey) is not null),
        new(Spamhaus, "Spamhaus", "RepuTrac: IP and domain blocklists", "Scanning__SpamhausDqsKey", Blocklists.ValidDqsKey(scanning.Value.SpamhausDqsKey) is not null),
        new(AbuseCh, "abuse.ch", "RepuTrac, Domain Reputation: malware links (URLhaus)", "Scanning__AbuseChAuthKey", Key(scanning.Value.AbuseChAuthKey) is not null),
        new(Brevo, "Brevo", "Sends invitations, password resets and codes by e-mail", "Email__BrevoApi__ApiKey", Key(email.Value.BrevoApi.ApiKey) is not null),
    ];

    public EmailStatusDto Email => new(
        email.Value.Enabled,
        email.Value.Transport == EmailTransport.BrevoApi ? "Brevo API" : "SMTP",
        email.Value.FromAddress);

    public string? EmailSubjectTag => email.Value.SubjectTag;

    public async Task<IntegrationTestResult> TestAsync(string providerCode, CancellationToken cancellationToken)
    {
        try
        {
            return providerCode switch
            {
                AbuseIpDb => await TestAbuseIpDbAsync(cancellationToken).ConfigureAwait(false),
                Spamhaus => await TestSpamhausAsync(cancellationToken).ConfigureAwait(false),
                AbuseCh => await TestAbuseChAsync(cancellationToken).ConfigureAwait(false),
                Brevo => await TestBrevoAsync(cancellationToken).ConfigureAwait(false),
                _ => throw new NotFoundException("provider"),
            };
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return Unreachable;
        }
    }

    /// <summary>Looks up 127.0.0.1, which says nothing about a customer. Uses one of the day's checks.</summary>
    private async Task<IntegrationTestResult> TestAbuseIpDbAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.abuseipdb.com/api/v2/check?ipAddress=127.0.0.1&maxAgeInDays=1");
        request.Headers.TryAddWithoutValidation("Key", Key(scanning.Value.AbuseIpDbKey));
        var (status, _) = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        return Outcome(status);
    }

    /// <summary>The list's own test entry is always listed, so any other answer means the key does not work.</summary>
    private async Task<IntegrationTestResult> TestSpamhausAsync(CancellationToken cancellationToken)
    {
        var list = Blocklists.For(scanning.Value.SpamhausDqsKey).Single(l => l.Spamhaus);
        var answer = await new DohClient(httpClients)
            .QueryAsync(DohProvider.Cloudflare, Blocklists.TestName(list.Zone), DnsRecordType.A, cancellationToken)
            .ConfigureAwait(false);
        if (answer.Outcome == DnsOutcome.Error)
        {
            // A refused key and a DNS problem look the same here.
            return new IntegrationTestResult(false, "Spamhaus gave no answer. Try again in a few minutes; if it keeps failing, check the key.");
        }

        return Blocklists.Interpret(list, answer).Answer == ZoneAnswer.Listed ? Connected : Rejected;
    }

    /// <summary>Asks URLhaus about example.com (a reserved name).</summary>
    private async Task<IntegrationTestResult> TestAbuseChAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://urlhaus-api.abuse.ch/v1/host/")
        {
            Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("host", "example.com")]),
        };
        request.Headers.TryAddWithoutValidation("Auth-Key", Key(scanning.Value.AbuseChAuthKey));
        var (status, body) = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (status != HttpStatusCode.OK || body is null)
        {
            return Outcome(status);
        }

        using var document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 16 });
        return document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty("query_status", out var answer)
            && answer.ValueKind == JsonValueKind.String
            && answer.GetString() is "ok" or "no_results"
                ? Connected
                : Rejected;
    }

    /// <summary>Reads the account the key belongs to; the answer itself is not used or kept. Sends no e-mail.</summary>
    private async Task<IntegrationTestResult> TestBrevoAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.brevo.com/v3/account");
        request.Headers.TryAddWithoutValidation("api-key", Key(email.Value.BrevoApi.ApiKey));
        var (status, _) = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        return Outcome(status);
    }

    private async Task<(HttpStatusCode Status, byte[]? Body)> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Accept.ParseAdd("application/json");
        using var response = await httpClients.CreateClient(HttpClientName)
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        var body = response.StatusCode == HttpStatusCode.OK
            ? await OutboundSafety.ReadLimitedAsync(response.Content, MaxBytes, cancellationToken).ConfigureAwait(false)
            : null;
        return (response.StatusCode, body);
    }

    private static IntegrationTestResult Outcome(HttpStatusCode status) => status switch
    {
        HttpStatusCode.OK => Connected,
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => Rejected,
        HttpStatusCode.TooManyRequests => Limited,
        _ => Unreachable,
    };

    /// <summary>A key is printable ASCII without spaces (same rule as the scanners); anything else is not used.</summary>
    private static string? Key(string? value)
    {
        var key = value?.Trim();
        return key is { Length: >= 16 and <= 200 } && key.All(c => c > ' ' && c < 127) ? key : null;
    }
}