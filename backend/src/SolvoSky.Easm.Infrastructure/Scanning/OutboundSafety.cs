using System.Net;
using System.Net.Http;
using System.Net.Sockets;

using SolvoSky.Easm.Application.Common.Validation;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// SSRF guard for every outbound connection the scanner makes (SEC-SCN-04, SEC-IO-07). The connection is opened
/// by our own callback: the host name is resolved, every non-public address (private, loopback, link-local,
/// cloud metadata 169.254.169.254, reserved …) is dropped, only the allowed ports are used, and the socket
/// connects to the checked address itself – so DNS rebinding between "check" and "connect" is impossible.
/// </summary>
internal static class OutboundSafety
{
    /// <summary>Handler for calls to fixed data sources (DoH, crt.sh, RDAP …): HTTPS on 443 only, no proxy, no cookies.</summary>
    public static SocketsHttpHandler CreatePublicHttpsHandler() => new()
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseProxy = false,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
        ConnectTimeout = TimeSpan.FromSeconds(10),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        MaxConnectionsPerServer = 8,
        MaxResponseHeadersLength = 64,
        ConnectCallback = (context, cancellationToken) => ConnectPublicAsync(context.DnsEndPoint, [443], null, cancellationToken),
    };

    /// <summary>
    /// Opens a TCP connection to <paramref name="endpoint"/> using only public addresses.
    /// <paramref name="pinned"/>: addresses already proven by our resolver (used instead of a new lookup).
    /// </summary>
    public static async ValueTask<Stream> ConnectPublicAsync(
        DnsEndPoint endpoint,
        IReadOnlyCollection<int> allowedPorts,
        IReadOnlyList<IPAddress>? pinned,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        if (!allowedPorts.Contains(endpoint.Port))
        {
            throw new HttpRequestException(HttpRequestError.ConnectionError, "Port not allowed for scanner connections.");
        }

        IReadOnlyList<IPAddress> candidates;
        if (pinned is not null)
        {
            candidates = pinned;
        }
        else if (IPAddress.TryParse(endpoint.Host, out _))
        {
            throw new HttpRequestException(HttpRequestError.ConnectionError, "IP literals are not allowed for scanner connections.");
        }
        else
        {
            candidates = await System.Net.Dns.GetHostAddressesAsync(endpoint.Host, cancellationToken).ConfigureAwait(false);
        }

        var addresses = candidates.Where(IpRanges.IsPublic).Take(4).ToList();
        if (addresses.Count == 0)
        {
            throw new HttpRequestException(HttpRequestError.ConnectionError, "No public address to connect to.");
        }

        Exception? last = null;
        foreach (var address in addresses)
        {
            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, endpoint.Port), cancellationToken).ConfigureAwait(false);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException exception)
            {
                socket.Dispose();
                last = exception;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        throw new HttpRequestException(HttpRequestError.ConnectionError, "Could not connect to any public address.", last);
    }

    /// <summary>Reads at most <paramref name="maxBytes"/>; returns null when the body is larger (never buffers more).</summary>
    public static async Task<byte[]?> ReadLimitedAsync(HttpContent content, int maxBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.Headers.ContentLength is { } length && length > maxBytes)
        {
            return null;
        }

        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    /// <summary>Removes control characters and collapses white space in text taken from the internet; clips it.</summary>
    public static string? CleanText(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var builder = new System.Text.StringBuilder(Math.Min(value.Length, maxLength));
        var lastWasSpace = false;
        foreach (var character in value)
        {
            if (builder.Length >= maxLength)
            {
                break;
            }

            if (char.IsWhiteSpace(character) || char.IsControl(character))
            {
                if (!lastWasSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                    lastWasSpace = true;
                }

                continue;
            }

            // Drop bidi overrides and other format characters that can disguise text in the UI.
            if (char.GetUnicodeCategory(character) == System.Globalization.UnicodeCategory.Format)
            {
                continue;
            }

            builder.Append(character);
            lastWasSpace = false;
        }

        var text = builder.ToString().Trim();
        return text.Length == 0 ? null : text;
    }
}
