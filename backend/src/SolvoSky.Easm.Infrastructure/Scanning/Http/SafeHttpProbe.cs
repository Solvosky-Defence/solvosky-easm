using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;

using SolvoSky.Easm.Application.Common.Validation;

namespace SolvoSky.Easm.Infrastructure.Scanning.Http;

/// <summary>Result of a light HTTP check of one host. Error codes are fixed strings, never server text.</summary>
internal sealed record ProbeResult(
    int? HttpStatus,
    int? HttpsStatus,
    bool? HttpsRedirect,
    string? Title,
    string? Server,
    string? Error,
    string? CertificateIssuer = null,
    DateTimeOffset? CertificateExpiresAt = null);

/// <summary>
/// One web page as the scanner saw it (InfraSight Tech Stack): status, response headers (lower-case names, cleaned
/// values), cookie names (never values), the first part of the HTML and where an off-host redirect points.
/// </summary>
internal sealed record PageResult(
    Uri? Url,
    int? Status,
    IReadOnlyDictionary<string, string> Headers,
    IReadOnlyList<string> CookieNames,
    string Html,
    string? RedirectsTo,
    string? CertificateIssuer,
    string? Error)
{
    public static PageResult Failed(string error) =>
        new(null, null, new Dictionary<string, string>(StringComparer.Ordinal), [], string.Empty, null, null, error);

    /// <summary>The HTML was longer than the read limit: only its first part is in <see cref="Html"/>.</summary>
    public bool HtmlTruncated { get; init; }

    /// <summary>
    /// Only for <see cref="SafeHttpProbe.FetchPanelAsync"/>: why the HTTPS certificate is not valid ("issued for another
    /// name", "not trusted …"), or null when it is valid or the page came over plain HTTP.
    /// </summary>
    public string? CertificateProblem { get; init; }

    /// <summary>
    /// Why this response is not the site's own page, or null when it is (a 2xx answer): unreachable, a redirect that
    /// was not followed, a block page (bot protection, login wall), a rate limit or an error page. The headers and
    /// HTML of such a response belong to a gateway or an error handler, so judging them gives false results.
    /// </summary>
    public string? NotOwnPageReason => Status switch
    {
        null => Error ?? "unreachable",
        _ when RedirectsTo is not null => "redirects_to_other_host",
        >= 300 and < 400 => "redirect_not_followed",
        401 or 403 => "blocked",
        429 => "rate_limited",
        >= 500 => "server_error",
        >= 400 => "error_page",
        _ => null,
    };
}

/// <summary>
/// Proves a host a page redirects to: returns its public addresses when the scanner allows following the redirect
/// (e.g. the organisation's own domain) and BOTH resolvers confirm the name, else null (the redirect is not followed).
/// </summary>
internal delegate Task<IReadOnlyList<IPAddress>?> RedirectHostProof(string host, CancellationToken cancellationToken);

/// <summary>
/// Light, read-only check of a proven host (SRS FR-AS-SD-05): one GET to http://host/ and one to https://host/,
/// ports 80 and 443 only. Safety:
/// <list type="bullet">
/// <item>The connection goes ONLY to the public addresses our two resolvers proved (pinned), never to a fresh
/// lookup – no DNS rebinding, no route to private networks or cloud metadata.</item>
/// <item>No redirects are followed, no cookies, no proxy, no credentials; at most 64 KB of an HTML body is read.</item>
/// <item>Certificates are validated normally; an invalid certificate is reported, not bypassed.</item>
/// <item>Title and Server header are cleaned (control and format characters removed, clipped) and stored as plain text.</item>
/// </list>
/// One instance per scan run (it owns the connection pool and the pinned addresses).
/// </summary>
internal sealed partial class SafeHttpProbe : IDisposable
{
    private const int MaxBodyBytes = 64 * 1024;
    /// <summary>
    /// Most HTML read from one page. Library scripts are often at the very end of large pages, so the limit is
    /// generous; it is still a hard cap, whatever the server claims about the length.
    /// </summary>
    private const int MaxPageBytes = 2 * 1024 * 1024;
    private const int MaxHeaders = 80;
    private const int MaxCookies = 30;
    private const int MaxRedirects = 3;
    private static readonly int[] AllowedPorts = [80, 443];

    /// <summary>
    /// Ports of hosting and admin panels (cPanel, WHM, webmail, DirectAdmin, Plesk, Cockpit, Webmin).
    /// Only <see cref="FetchPanelAsync"/> connects to them, and only for an address our own code builds.
    /// </summary>
    public static readonly IReadOnlySet<int> PanelPorts = new HashSet<int> { 2082, 2083, 2086, 2087, 2096, 2222, 8443, 8880, 9090, 10000 };

    /// <summary>Ports the certificate-tolerant client may connect to: the panel ports and HTTPS (<see cref="FetchHomeAnyCertificateAsync"/>).</summary>
    private static readonly IReadOnlySet<int> AnyCertificatePorts = new HashSet<int>(PanelPorts) { 443 };
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(8);

    private readonly ConcurrentDictionary<string, IReadOnlyList<IPAddress>> pinned = new(StringComparer.Ordinal);

    /// <summary>Hosts proven because a page redirected to them (<see cref="RedirectHostProof"/>); kept for the probe's life.</summary>
    private readonly ConcurrentDictionary<string, IReadOnlyList<IPAddress>> followed = new(StringComparer.Ordinal);

    /// <summary>Issuer and expiry of the TLS certificate each host presented (read during the normal handshake).</summary>
    private readonly ConcurrentDictionary<string, (string? Issuer, DateTimeOffset NotAfter)> certificates = new(StringComparer.Ordinal);
    private readonly HttpClient client;
    private readonly HttpClient panelClient;

    /// <summary>Certificate problem of the last panel page read per host (see <see cref="FetchPanelAsync"/>).</summary>
    private readonly ConcurrentDictionary<string, string?> panelCertificates = new(StringComparer.Ordinal);
    private readonly Pacer pacer;

    public SafeHttpProbe(string userAgent, int requestsPerSecond)
    {
        pacer = new Pacer(requestsPerSecond);
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromSeconds(5),
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            MaxConnectionsPerServer = 2,
            MaxResponseHeadersLength = 32,
            ConnectCallback = (context, cancellationToken) =>
            {
                var host = PinKey(context.DnsEndPoint.Host);
                return pinned.TryGetValue(host, out var addresses) || followed.TryGetValue(host, out addresses)
                    ? OutboundSafety.ConnectPublicAsync(context.DnsEndPoint, AllowedPorts, addresses, cancellationToken)
                    : throw new HttpRequestException(HttpRequestError.ConnectionError, "Host was not proven by the scanner.");
            },
            SslOptions = new SslClientAuthenticationOptions
            {
                // Validation is unchanged (only a valid chain is accepted); the callback just notes who issued the
                // certificate, so the table can show "Issued by" even when the certificate is invalid.
                RemoteCertificateValidationCallback = (sender, certificate, _, errors) =>
                {
                    var host = sender switch
                    {
                        HttpRequestMessage request => request.RequestUri?.Host,
                        SslStream stream => stream.TargetHostName,
                        _ => null,
                    };
                    if (host is not null && certificate is not null)
                    {
                        certificates[host.ToLowerInvariant()] = Describe(certificate);
                    }

                    return errors == SslPolicyErrors.None;
                },
            },
        };

        client = new HttpClient(handler, disposeHandler: true) { Timeout = Timeout.InfiniteTimeSpan };

        // Admin panels on their own ports almost always use a self-signed certificate. Their login page is only READ
        // (nothing is sent, no cookies, no credentials), so the certificate is accepted here and its problem reported –
        // the normal client above still accepts valid certificates only.
        var panelHandler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromSeconds(3),
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            MaxConnectionsPerServer = 2,
            MaxResponseHeadersLength = 32,
            ConnectCallback = (context, cancellationToken) =>
                pinned.TryGetValue(PinKey(context.DnsEndPoint.Host), out var addresses)
                    ? OutboundSafety.ConnectPublicAsync(context.DnsEndPoint, AnyCertificatePorts, addresses, cancellationToken)
                    : throw new HttpRequestException(HttpRequestError.ConnectionError, "Host was not proven by the scanner."),
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (sender, _, _, errors) =>
                {
                    var host = sender switch
                    {
                        HttpRequestMessage request => request.RequestUri?.Host,
                        SslStream stream => stream.TargetHostName,
                        _ => null,
                    };
                    if (host is not null)
                    {
                        panelCertificates[PinKey(host)] = CertificateProblemOf(errors);
                    }

                    return true;
                },
            },
        };
        panelClient = new HttpClient(panelHandler, disposeHandler: true) { Timeout = Timeout.InfiniteTimeSpan };
        panelClient.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        panelClient.DefaultRequestHeaders.Accept.ParseAdd("text/html,*/*;q=0.5");
        panelClient.DefaultRequestHeaders.AcceptEncoding.Add(new StringWithQualityHeaderValue("identity"));
        client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        client.DefaultRequestHeaders.Accept.ParseAdd("text/html,*/*;q=0.5");
        client.DefaultRequestHeaders.AcceptEncoding.Add(new StringWithQualityHeaderValue("identity"));
    }

    /// <param name="host">A proven, normalised host name.</param>
    /// <param name="addresses">The addresses proven for it; only public ones are used.</param>
    public async Task<ProbeResult> ProbeAsync(string host, IReadOnlyList<IPAddress> addresses, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(addresses);

        var publicAddresses = addresses.Where(IpRanges.IsPublic).ToList();
        if (publicAddresses.Count == 0)
        {
            return new ProbeResult(null, null, null, null, null, "no_public_address");
        }

        var key = PinKey(host);
        host = UriHost(host);
        pinned[key] = publicAddresses;
        try
        {
            // HTTP and HTTPS at the same time: a firewalled host costs one timeout, not two.
            var httpTask = GetAsync(new Uri($"http://{host}/"), cancellationToken);
            var httpsTask = GetAsync(new Uri($"https://{host}/"), cancellationToken);
            var http = await httpTask.ConfigureAwait(false);
            var https = await httpsTask.ConfigureAwait(false);

            bool? redirect = http.Status switch
            {
                null => null,
                >= 300 and < 400 => http.Location is { IsAbsoluteUri: true } location && location.Scheme == Uri.UriSchemeHttps,
                _ => false,
            };

            // Prefer what the HTTPS site says about itself; fall back to the HTTP answer.
            certificates.TryGetValue(host, out var certificate);
            var title = https.Title ?? http.Title;
            var server = https.Server ?? http.Server;
            var error = https.Status is null && http.Status is null ? https.Error ?? http.Error : https.Status is null ? https.Error : null;
            return new ProbeResult(
                http.Status,
                https.Status,
                redirect,
                title,
                server,
                error,
                certificate.Issuer,
                certificate.Issuer is null && certificate.NotAfter == default ? null : certificate.NotAfter);
        }
        finally
        {
            pinned.TryRemove(key, out _);
        }
    }

    /// <summary>
    /// Reads the home page of a proven host for technology fingerprinting: https first, then http. Redirects are
    /// followed only on the same host (at most 3); an off-host redirect is reported, not followed. Same safety rules
    /// as <see cref="ProbeAsync"/>: pinned public addresses, valid certificates, no cookies sent, size-capped.
    /// </summary>
    public Task<PageResult> FetchPageAsync(string host, IReadOnlyList<IPAddress> addresses, CancellationToken cancellationToken) =>
        FetchPageAsync(host, addresses, null, cancellationToken);

    /// <summary>
    /// As <see cref="FetchPageAsync(string, IReadOnlyList{IPAddress}, CancellationToken)"/>; a redirect to another host is
    /// followed when <paramref name="followRedirect"/> proves that host (same safety rules: proven public addresses only,
    /// ports 80/443, at most 3 redirects in all). <see cref="PageResult.Url"/> is then the page actually read.
    /// </summary>
    public async Task<PageResult> FetchPageAsync(string host, IReadOnlyList<IPAddress> addresses, RedirectHostProof? followRedirect, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(addresses);

        var publicAddresses = addresses.Where(IpRanges.IsPublic).ToList();
        if (publicAddresses.Count == 0)
        {
            return PageResult.Failed("no_public_address");
        }

        var key = PinKey(host);
        host = UriHost(host);
        pinned[key] = publicAddresses;
        try
        {
            var page = await FollowAsync(new Uri($"https://{host}/"), host, followRedirect, cancellationToken).ConfigureAwait(false);
            if (page.Status is null)
            {
                var plain = await FollowAsync(new Uri($"http://{host}/"), host, followRedirect, cancellationToken).ConfigureAwait(false);
                if (plain.Status is not null)
                {
                    page = plain;
                }
            }

            certificates.TryGetValue(host, out var certificate);
            return page with { CertificateIssuer = certificate.Issuer };
        }
        finally
        {
            pinned.TryRemove(key, out _);
        }
    }

    /// <summary>
    /// One GET of <paramref name="pathAndQuery"/> on a proven host (SurfaceWatch Subdomain Takeover and WAFlyzer): HTTPS
    /// first, then HTTP when HTTPS gives no answer. No redirect is followed – a redirect is returned as it is (with the
    /// other host in <see cref="PageResult.RedirectsTo"/>). Same safety rules as <see cref="ProbeAsync"/>: pinned public
    /// addresses, ports 80/443, valid certificates only, no cookies sent. Any text body is read (HTML, plain text, XML,
    /// JSON – provider error pages are often not HTML), at most 64 KB.
    /// </summary>
    /// <param name="pathAndQuery">Starts with "/"; built by our own code, never taken from a server.</param>
    public async Task<PageResult> FetchOnceAsync(string host, IReadOnlyList<IPAddress> addresses, string pathAndQuery, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(addresses);
        ArgumentException.ThrowIfNullOrWhiteSpace(pathAndQuery);
        if (!pathAndQuery.StartsWith('/') || pathAndQuery.StartsWith("//", StringComparison.Ordinal))
        {
            throw new ArgumentException("A path on the same host is required.", nameof(pathAndQuery));
        }

        var publicAddresses = addresses.Where(IpRanges.IsPublic).ToList();
        if (publicAddresses.Count == 0)
        {
            return PageResult.Failed("no_public_address");
        }

        var key = PinKey(host);
        host = UriHost(host);
        pinned[key] = publicAddresses;
        try
        {
            var page = await SendOnceAsync(new Uri($"https://{host}{pathAndQuery}"), host, cancellationToken).ConfigureAwait(false);
            if (page.Status is null)
            {
                var plain = await SendOnceAsync(new Uri($"http://{host}{pathAndQuery}"), host, cancellationToken).ConfigureAwait(false);
                if (plain.Status is not null)
                {
                    // HTTPS was refused because its certificate is not valid (what a browser shows as "not private").
                    page = page.Error == "tls_invalid" ? plain with { CertificateProblem = "not valid (browsers show a \"not private\" warning)" } : plain;
                }
            }

            return page;
        }
        finally
        {
            pinned.TryRemove(key, out _);
        }
    }

    /// <summary>
    /// Reads one page of an admin panel on its own port (<see cref="PanelPorts"/>): https first, then http on the same
    /// port. Same safety as <see cref="FetchOnceAsync"/> (pinned public addresses, no redirects followed, no cookies,
    /// 64 KB) except that a certificate that is not valid is accepted and reported in
    /// <see cref="PageResult.CertificateProblem"/> – nothing is sent to the panel, its page is only read.
    /// </summary>
    /// <param name="pathAndQuery">Starts with "/"; built by our own code or the same host's own redirect.</param>
    public async Task<PageResult> FetchPanelAsync(string host, IReadOnlyList<IPAddress> addresses, int port, string pathAndQuery, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(addresses);
        ArgumentException.ThrowIfNullOrWhiteSpace(pathAndQuery);
        if (!PanelPorts.Contains(port))
        {
            throw new ArgumentOutOfRangeException(nameof(port), "Not a panel port.");
        }

        if (!pathAndQuery.StartsWith('/') || pathAndQuery.StartsWith("//", StringComparison.Ordinal))
        {
            throw new ArgumentException("A path on the same host is required.", nameof(pathAndQuery));
        }

        var publicAddresses = addresses.Where(IpRanges.IsPublic).ToList();
        if (publicAddresses.Count == 0)
        {
            return PageResult.Failed("no_public_address");
        }

        var key = PinKey(host);
        host = UriHost(host);
        pinned[key] = publicAddresses;
        try
        {
            panelCertificates.TryRemove(key, out _);
            var page = await SendOnceAsync(new Uri($"https://{host}:{port.ToString(CultureInfo.InvariantCulture)}{pathAndQuery}"), host, cancellationToken, panelClient).ConfigureAwait(false);
            if (page.Status is not null)
            {
                return page with { CertificateProblem = panelCertificates.GetValueOrDefault(key) };
            }

            if (page.Error == "timeout")
            {
                // Nothing answered in time: plain HTTP on the same port would only wait again.
                return page;
            }

            var plain = await SendOnceAsync(new Uri($"http://{host}:{port.ToString(CultureInfo.InvariantCulture)}{pathAndQuery}"), host, cancellationToken, panelClient).ConfigureAwait(false);
            return plain.Status is not null ? plain : page;
        }
        finally
        {
            pinned.TryRemove(key, out _);
        }
    }

    /// <summary>
    /// One GET of https://host/ that accepts a certificate that is not valid (expired, self-signed, issued for another
    /// name) and reports its problem in <see cref="PageResult.CertificateProblem"/>: a browser shows such a site after a
    /// warning, so it is a website. Used only after <see cref="FetchPageAsync(string, IReadOnlyList{IPAddress}, CancellationToken)"/>
    /// failed with <c>tls_invalid</c>. Same safety as <see cref="FetchPanelAsync"/>: pinned public addresses, port 443, the page
    /// is only read (nothing sent, no cookies), no redirect followed, 64 KB.
    /// </summary>
    public async Task<PageResult> FetchHomeAnyCertificateAsync(string host, IReadOnlyList<IPAddress> addresses, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(addresses);
        var publicAddresses = addresses.Where(IpRanges.IsPublic).ToList();
        if (publicAddresses.Count == 0)
        {
            return PageResult.Failed("no_public_address");
        }

        var key = PinKey(host);
        host = UriHost(host);
        pinned[key] = publicAddresses;
        try
        {
            panelCertificates.TryRemove(key, out _);
            var page = await SendOnceAsync(new Uri($"https://{host}/"), host, cancellationToken, panelClient).ConfigureAwait(false);
            return page with { CertificateProblem = panelCertificates.GetValueOrDefault(key) };
        }
        finally
        {
            pinned.TryRemove(key, out _);
        }
    }

    private static string? CertificateProblemOf(SslPolicyErrors errors) =>
        errors == SslPolicyErrors.None ? null
        : errors.HasFlag(SslPolicyErrors.RemoteCertificateNotAvailable) ? "no certificate"
        : errors.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch) && errors.HasFlag(SslPolicyErrors.RemoteCertificateChainErrors) ? "issued for another name and not trusted (self-signed or unknown issuer)"
        : errors.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch) ? "issued for another name"
        : "not trusted (self-signed, expired or unknown issuer)";

    private async Task<PageResult> SendOnceAsync(Uri uri, string host, CancellationToken cancellationToken, HttpClient? via = null)
    {
        await pacer.WaitAsync(cancellationToken).ConfigureAwait(false);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RequestTimeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            using var response = await (via ?? client).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            var status = (int)response.StatusCode;
            var location = response.Headers.Location is { } l ? (l.IsAbsoluteUri ? l : new Uri(uri, l)) : null;
            if (status is >= 300 and < 400)
            {
                var other = location is not null && !string.Equals(location.Host, host.Trim('[', ']'), StringComparison.OrdinalIgnoreCase)
                    ? OutboundSafety.CleanText(location.Host.ToLowerInvariant(), 253)
                    : null;
                return Read(response, uri, string.Empty, other);
            }

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            var text = mediaType is null
                || mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
                || mediaType.EndsWith("/xml", StringComparison.OrdinalIgnoreCase)
                || mediaType.EndsWith("+xml", StringComparison.OrdinalIgnoreCase)
                || mediaType.EndsWith("/json", StringComparison.OrdinalIgnoreCase)
                || mediaType.Contains("javascript", StringComparison.OrdinalIgnoreCase); // script files (Library Scanner)
            var (body, truncated) = text
                ? await ReadPageAsync(response.Content, MaxBodyBytes, timeout.Token).ConfigureAwait(false)
                : (string.Empty, false);
            return Read(response, uri, body, null) with { HtmlTruncated = truncated };
        }
        catch (HttpRequestException exception) when (exception.InnerException is AuthenticationException)
        {
            return PageResult.Failed("tls_invalid");
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return PageResult.Failed(exception is OperationCanceledException ? "timeout" : "unreachable");
        }
    }

    /// <summary>
    /// The host as written in a URL: an IPv6 address in brackets (an IP address identifier is probed by its address,
    /// with no host name; such a site rarely has a certificate for its address, so HTTPS often stays unanswered).
    /// </summary>
    internal static string UriHost(string host) =>
        host.Contains(':', StringComparison.Ordinal) && !host.StartsWith('[') && IPAddress.TryParse(host, out var address) && address.AddressFamily == AddressFamily.InterNetworkV6
            ? $"[{address}]"
            : host;

    /// <summary>Key of the pinned addresses: lower-case host, an IPv6 address without brackets.</summary>
    private static string PinKey(string host) => host.Trim('[', ']').ToLowerInvariant();

    private async Task<PageResult> FollowAsync(Uri start, string host, RedirectHostProof? followRedirect, CancellationToken cancellationToken)
    {
        var uri = start;
        for (var hop = 0; ; hop++)
        {
            await pacer.WaitAsync(cancellationToken).ConfigureAwait(false);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(RequestTimeout);
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
                var status = (int)response.StatusCode;
                var location = response.Headers.Location is { } l ? (l.IsAbsoluteUri ? l : new Uri(uri, l)) : null;
                if (status is >= 300 and < 400 && location is not null && location.Scheme is "http" or "https")
                {
                    var sameHost = string.Equals(location.Host, host, StringComparison.OrdinalIgnoreCase) && location.IsDefaultPort;
                    var hostReached = location.IsDefaultPort && string.Equals(location.Host, uri.Host, StringComparison.OrdinalIgnoreCase);
                    if (hop < MaxRedirects
                        && (sameHost || hostReached || (followRedirect is not null && location.IsDefaultPort
                            && await ProveRedirectAsync(location.Host, followRedirect, cancellationToken).ConfigureAwait(false))))
                    {
                        uri = location;
                        continue;
                    }

                    var target = sameHost ? null : OutboundSafety.CleanText(location.Host.ToLowerInvariant(), 253);
                    return Read(response, uri, string.Empty, target);
                }

                var (html, truncated) = response.Content.Headers.ContentType?.MediaType is "text/html" or "application/xhtml+xml"
                    ? await ReadPageAsync(response.Content, MaxPageBytes, timeout.Token).ConfigureAwait(false)
                    : (string.Empty, false);
                return Read(response, uri, html, null) with { HtmlTruncated = truncated };
            }
            catch (HttpRequestException exception) when (exception.InnerException is AuthenticationException)
            {
                return PageResult.Failed("tls_invalid");
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException
                || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                return PageResult.Failed(exception is OperationCanceledException ? "timeout" : "unreachable");
            }
        }
    }

    /// <summary>A redirect target is reachable only after <paramref name="prove"/> confirmed it; bare IP addresses never are.</summary>
    private async Task<bool> ProveRedirectAsync(string host, RedirectHostProof prove, CancellationToken cancellationToken)
    {
        var key = PinKey(host);
        if (followed.ContainsKey(key))
        {
            return true;
        }

        if (pinned.TryGetValue(key, out var known))
        {
            followed.TryAdd(key, known);
            return true;
        }

        if (IPAddress.TryParse(key, out _))
        {
            return false;
        }

        var addresses = (await prove(key, cancellationToken).ConfigureAwait(false))?.Where(IpRanges.IsPublic).ToList();
        if (addresses is not { Count: > 0 })
        {
            return false;
        }

        followed.TryAdd(key, addresses);
        return true;
    }

    private static PageResult Read(HttpResponseMessage response, Uri url, string html, string? redirectsTo)
    {
        var headers = new Dictionary<string, string>(StringComparer.Ordinal);
        var cookies = new List<string>();
        foreach (var (name, values) in response.Headers.Concat(response.Content.Headers))
        {
            var key = name.ToLowerInvariant();
            if (key == "set-cookie")
            {
                // Cookie NAMES only (they identify the platform); values are never read or stored.
                foreach (var cookie in values.Take(MaxCookies))
                {
                    var equals = cookie.IndexOf('=', StringComparison.Ordinal);
                    if (equals > 0 && OutboundSafety.CleanText(cookie[..equals].Trim(), 60) is { } cookieName)
                    {
                        cookies.Add(cookieName);
                    }
                }
            }
            else if (headers.Count < MaxHeaders && OutboundSafety.CleanText(string.Join(", ", values), MaxHeaderLength(key)) is { } value)
            {
                headers[key] = value;
            }
        }

        return new PageResult(url, (int)response.StatusCode, headers, cookies.Distinct(StringComparer.Ordinal).ToList(), html, redirectsTo, null, null);
    }

    /// <summary>
    /// Header values are clipped to 300 characters, except Content-Security-Policy: a real policy is often longer, and a
    /// clipped one would be judged wrongly (Header Health). Still cleaned and bounded.
    /// </summary>
    private static int MaxHeaderLength(string name) =>
        name is "content-security-policy" or "content-security-policy-report-only" ? 4096 : 300;

    /// <summary>At most <paramref name="maxBytes"/> of the body as text, and whether the body was longer.</summary>
    private static async Task<(string Text, bool Truncated)> ReadPageAsync(HttpContent content, int maxBytes, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[64 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            var room = maxBytes - (int)buffer.Length;
            if (read > room)
            {
                buffer.Write(chunk, 0, room);
                return (Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length), true);
            }

            buffer.Write(chunk, 0, read);
        }

        return (Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length), false);
    }

    public void Dispose()
    {
        client.Dispose();
        panelClient.Dispose();
        pacer.Dispose();
    }

    private async Task<Answer> GetAsync(Uri uri, CancellationToken cancellationToken)
    {
        await pacer.WaitAsync(cancellationToken).ConfigureAwait(false);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RequestTimeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);

            var status = (int)response.StatusCode;
            var server = OutboundSafety.CleanText(response.Headers.Server.ToString(), 100);
            string? title = null;
            if (status is >= 200 and < 300 && response.Content.Headers.ContentType?.MediaType is "text/html" or "application/xhtml+xml")
            {
                title = await ReadTitleAsync(response.Content, timeout.Token).ConfigureAwait(false);
            }

            return new Answer(status, response.Headers.Location, title, server, null);
        }
        catch (HttpRequestException exception) when (exception.InnerException is AuthenticationException)
        {
            return new Answer(null, null, null, null, "tls_invalid");
        }
        catch (HttpRequestException)
        {
            return new Answer(null, null, null, null, "unreachable");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new Answer(null, null, null, null, "timeout");
        }
        catch (IOException)
        {
            return new Answer(null, null, null, null, "unreachable");
        }
    }

    private static async Task<string?> ReadTitleAsync(HttpContent content, CancellationToken cancellationToken)
    {
        // Read the first 64 KB only, whatever the server claims about the length.
        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        var buffer = new byte[MaxBodyBytes];
        var total = 0;
        int read;
        while (total < buffer.Length && (read = await stream.ReadAsync(buffer.AsMemory(total), cancellationToken).ConfigureAwait(false)) > 0)
        {
            total += read;
        }

        return ExtractTitle(Encoding.UTF8.GetString(buffer, 0, total));
    }

    /// <summary>Text of the first &lt;title&gt;, HTML-decoded, cleaned and clipped to 200 characters.</summary>
    internal static string? ExtractTitle(string html)
    {
        try
        {
            var match = TitleRegex().Match(html);
            return match.Success ? OutboundSafety.CleanText(WebUtility.HtmlDecode(match.Groups[1].Value), 200) : null;
        }
        catch (RegexMatchTimeoutException)
        {
            return null;
        }
    }

    [GeneratedRegex("<title[^>]{0,200}>([^<]{0,1000})</title>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex TitleRegex();

    /// <summary>Issuer organisation (O=), else its common name, and the expiry date of a presented certificate.</summary>
    internal static (string? Issuer, DateTimeOffset NotAfter) Describe(X509Certificate certificate)
    {
        using var copy = new X509Certificate2(certificate);
        string? organisation = null;
        foreach (var part in copy.IssuerName.EnumerateRelativeDistinguishedNames())
        {
            if (part.GetSingleElementType().Value == "2.5.4.10")
            {
                organisation = part.GetSingleElementValue();
            }
        }

        var issuer = OutboundSafety.CleanText(organisation ?? copy.GetNameInfo(X509NameType.SimpleName, forIssuer: true), 100);
        return (string.IsNullOrWhiteSpace(issuer) ? null : issuer, new DateTimeOffset(copy.NotAfter.ToUniversalTime()));
    }

    private sealed record Answer(int? Status, Uri? Location, string? Title, string? Server, string? Error);
}