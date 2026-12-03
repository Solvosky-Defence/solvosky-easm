using System.Net;

using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.MailShield;

/// <summary>Body of a small HTTPS file (MTA-STS policy, BIMI logo or certificate), or why it could not be read.</summary>
internal sealed record WebFile(bool Ok, byte[] Body, string? ContentType, string? Error);

/// <summary>
/// Fetches small files named by a domain's own DNS records. HTTPS on port 443 to public addresses only, no
/// redirects, no cookies, certificates validated, size-capped (<see cref="OutboundSafety.CreatePublicHttpsHandler"/>).
/// </summary>
internal static class MailWeb
{
    public const string HttpClientName = "scanner-mail-web";

    public static async Task<WebFile> GetAsync(IHttpClientFactory factory, Uri url, int maxBytes, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await factory.CreateClient(HttpClientName).GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return new WebFile(false, [], null, "http_" + (int)response.StatusCode);
            }

            var body = await OutboundSafety.ReadLimitedAsync(response.Content, maxBytes, cancellationToken).ConfigureAwait(false);
            return body is null
                ? new WebFile(false, [], null, "too_large")
                : new WebFile(true, body, response.Content.Headers.ContentType?.MediaType, null);
        }
        catch (HttpRequestException exception) when (exception.InnerException is System.Security.Authentication.AuthenticationException)
        {
            return new WebFile(false, [], null, "tls_invalid");
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return new WebFile(false, [], null, "unreachable");
        }
    }
}
