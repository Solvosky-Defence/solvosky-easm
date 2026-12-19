using System.Net;
using System.Security.Authentication;

using SolvoSky.Easm.Application.Common.Validation;

namespace SolvoSky.Easm.Infrastructure.Scanning.Http;

/// <summary>
/// The attributes of one Set-Cookie header (App Misconfiguration). The cookie's VALUE is never read or stored, only its
/// name and flags.
/// </summary>
internal sealed record CookieFlags(string Name, bool Secure, bool HttpOnly, string? SameSite, string? Domain, bool Persistent);

/// <summary>
/// One request App Misconfiguration sends, built by our own code only: a read-only method, a path on the same host and,
/// for the CORS check, a test Origin. Nothing else (no body, no credentials, no cookies) is ever sent.
/// </summary>
internal sealed record RawRequest(string Scheme, string Method, string PathAndQuery, string? Origin = null, bool AnyContent = false);

/// <summary>A response as read for App Misconfiguration: status, headers (lower-case, cleaned), cookie flags and the first part of the body.</summary>
internal sealed record RawResponse(
    Uri Url,
    int? Status,
    IReadOnlyDictionary<string, string> Headers,
    IReadOnlyList<CookieFlags> Cookies,
    string Body,
    string? Error)
{
    public static RawResponse Failed(Uri url, string error) =>
        new(url, null, new Dictionary<string, string>(StringComparer.Ordinal), [], string.Empty, error);

    public string? Header(string name) =>
        Headers.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;
}

/// <summary>
/// Requests of App Misconfiguration (Vulnerability Radar): GET, HEAD, OPTIONS and TRACE only, on ports 80/443 of a
/// proven host, with the same safety as every other probe – pinned public addresses, valid certificates only, no redirects
/// followed, no cookies or credentials sent, at most 64 KB of the body read, paced with all other requests.
/// </summary>
internal sealed partial class SafeHttpProbe
{
    private static readonly HashSet<string> RawMethods = new(StringComparer.Ordinal) { "GET", "HEAD", "OPTIONS", "TRACE" };

    /// <summary>Sends one <paramref name="request"/> to a proven host and reads the answer (never follows a redirect).</summary>
    /// <param name="host">A proven, normalised host name.</param>
    /// <param name="addresses">The addresses proven for it; only public ones are used.</param>
    public async Task<RawResponse> SendRawAsync(string host, IReadOnlyList<IPAddress> addresses, RawRequest request, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(addresses);
        ArgumentNullException.ThrowIfNull(request);
        if (request.Scheme is not ("https" or "http") || !RawMethods.Contains(request.Method))
        {
            throw new ArgumentException("Only GET, HEAD, OPTIONS and TRACE over http or https are allowed.", nameof(request));
        }

        if (!request.PathAndQuery.StartsWith('/') || request.PathAndQuery.StartsWith("//", StringComparison.Ordinal))
        {
            throw new ArgumentException("A path on the same host is required.", nameof(request));
        }

        var key = PinKey(host);
        var uri = new Uri($"{request.Scheme}://{UriHost(host)}{request.PathAndQuery}");
        var publicAddresses = addresses.Where(IpRanges.IsPublic).ToList();
        if (publicAddresses.Count == 0)
        {
            return RawResponse.Failed(uri, "no_public_address");
        }

        pinned[key] = publicAddresses;
        try
        {
            await pacer.WaitAsync(cancellationToken).ConfigureAwait(false);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(RequestTimeout);
            using var message = new HttpRequestMessage(new HttpMethod(request.Method), uri);
            if (request.Origin is { } origin)
            {
                message.Headers.TryAddWithoutValidation("Origin", origin);
            }

            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            var readBody = request.Method is "GET" or "TRACE" && (int)response.StatusCode is < 300 or >= 400
                && (request.AnyContent || IsText(response.Content.Headers.ContentType?.MediaType));
            var (body, _) = readBody
                ? await ReadPageAsync(response.Content, MaxBodyBytes, timeout.Token).ConfigureAwait(false)
                : (string.Empty, false);
            return ReadRaw(response, uri, body);
        }
        catch (HttpRequestException exception) when (exception.InnerException is AuthenticationException)
        {
            return RawResponse.Failed(uri, "tls_invalid");
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return RawResponse.Failed(uri, exception is OperationCanceledException ? "timeout" : "unreachable");
        }
        finally
        {
            pinned.TryRemove(key, out _);
        }
    }

    private static bool IsText(string? mediaType) =>
        mediaType is null
        || mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
        || mediaType.EndsWith("/xml", StringComparison.OrdinalIgnoreCase)
        || mediaType.EndsWith("+xml", StringComparison.OrdinalIgnoreCase)
        || mediaType.EndsWith("/json", StringComparison.OrdinalIgnoreCase)
        || mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase)
        || mediaType.Contains("javascript", StringComparison.OrdinalIgnoreCase)
        || mediaType.Equals("message/http", StringComparison.OrdinalIgnoreCase);

    private static RawResponse ReadRaw(HttpResponseMessage response, Uri url, string body)
    {
        var headers = new Dictionary<string, string>(StringComparer.Ordinal);
        var cookies = new List<CookieFlags>();
        foreach (var (name, values) in response.Headers.Concat(response.Content.Headers))
        {
            var key = name.ToLowerInvariant();
            if (key == "set-cookie")
            {
                cookies.AddRange(values.Take(MaxCookies).Select(ParseCookie).OfType<CookieFlags>());
            }
            else if (headers.Count < MaxHeaders && OutboundSafety.CleanText(string.Join(", ", values), MaxHeaderLength(key)) is { } value)
            {
                headers[key] = value;
            }
        }

        return new RawResponse(url, (int)response.StatusCode, headers, cookies, body, null);
    }

    /// <summary>Name and attributes of a Set-Cookie header; the value between "=" and the first ";" is skipped, never kept.</summary>
    internal static CookieFlags? ParseCookie(string header)
    {
        var parts = header.Split(';');
        var equals = parts[0].IndexOf('=', StringComparison.Ordinal);
        if (equals <= 0 || OutboundSafety.CleanText(parts[0][..equals].Trim(), 60) is not { } name)
        {
            return null;
        }

        bool secure = false, httpOnly = false, persistent = false;
        string? sameSite = null, domain = null;
        foreach (var attribute in parts.Skip(1))
        {
            var pair = attribute.Split('=', 2);
            var attributeName = pair[0].Trim().ToLowerInvariant();
            var attributeValue = pair.Length == 2 ? pair[1].Trim() : string.Empty;
            switch (attributeName)
            {
                case "secure":
                    secure = true;
                    break;
                case "httponly":
                    httpOnly = true;
                    break;
                case "samesite":
                    sameSite = OutboundSafety.CleanText(attributeValue, 20);
                    break;
                case "domain":
                    domain = OutboundSafety.CleanText(attributeValue.TrimStart('.').ToLowerInvariant(), 253);
                    break;
                case "expires" or "max-age":
                    persistent = true;
                    break;
            }
        }

        return new CookieFlags(name, secure, httpOnly, sameSite, domain, persistent);
    }
}