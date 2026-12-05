using System.Net;
using System.Net.Sockets;
using System.Text;

using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.OpenPorts;

/// <summary>One port of one address: open or not, and what the service said by itself (if anything).</summary>
internal sealed record PortResult(int Port, bool Open, string? Service, string? Banner);

/// <summary>
/// Light, non-intrusive TCP check of one port: connect (to a verified, public address only, through
/// <see cref="OutboundSafety"/>), read what the service sends on its own for up to 2 seconds (SSH, FTP, mail, MySQL
/// and VNC greet first), close. Nothing is ever sent – no request, no login, no exploit. A refused or silent port
/// is simply "not open".
/// </summary>
internal static class PortProbe
{
    private const int MaxBannerBytes = 256;
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan BannerTimeout = TimeSpan.FromSeconds(2);

    public static async Task<PortResult> CheckAsync(IPAddress address, int port, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (!IpRanges.IsPublic(address) || port is < 1 or > 65535)
        {
            return new PortResult(port, false, null, null);
        }

        Stream stream;
        using (var connect = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            connect.CancelAfter(ConnectTimeout);
            try
            {
                stream = await OutboundSafety.ConnectPublicAsync(new DnsEndPoint(address.ToString(), port), [port], [address], connect.Token).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is HttpRequestException or SocketException or IOException
                || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                return new PortResult(port, false, null, null);
            }
        }

        await using (stream.ConfigureAwait(false))
        {
            var bytes = await ReadGreetingAsync(stream, cancellationToken).ConfigureAwait(false);
            var (service, banner) = Identify(port, bytes);
            return new PortResult(port, true, service, banner);
        }
    }

    private static async Task<byte[]> ReadGreetingAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(BannerTimeout);
        var buffer = new byte[MaxBannerBytes];
        try
        {
            var read = await stream.ReadAsync(buffer, timeout.Token).ConfigureAwait(false);
            return buffer.AsSpan(0, read).ToArray();
        }
        catch (Exception exception) when (exception is IOException or SocketException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return []; // the service waits for the client (web, databases …): open, no greeting
        }
    }

    /// <summary>
    /// The service, when its own greeting proves it (else null: identified by the port number only), and the greeting
    /// as plain printable text (at most 120 characters).
    /// </summary>
    internal static (string? Service, string? Banner) Identify(int port, ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty)
        {
            return (null, null);
        }

        // MySQL / MariaDB handshake: 3-byte length, sequence 0, protocol version 10, then the server version.
        if (bytes.Length > 6 && bytes[3] == 0 && bytes[4] == 0x0A)
        {
            var end = bytes[5..].IndexOf((byte)0);
            var version = Printable(end > 0 ? bytes.Slice(5, end) : bytes[5..]);
            return ("MySQL", version is null ? "MySQL handshake" : $"MySQL {version}");
        }

        var text = Printable(bytes);
        if (text is null)
        {
            return (null, null);
        }

        if (text.StartsWith("SSH-", StringComparison.Ordinal))
        {
            return ("SSH", text);
        }

        if (text.StartsWith("RFB ", StringComparison.Ordinal))
        {
            return ("VNC", text);
        }

        if (text.StartsWith("+OK", StringComparison.Ordinal))
        {
            return ("POP3", text);
        }

        if (text.StartsWith("* OK", StringComparison.Ordinal))
        {
            return ("IMAP", text);
        }

        if (text.StartsWith("220", StringComparison.Ordinal))
        {
            var smtp = text.Contains("SMTP", StringComparison.OrdinalIgnoreCase) || port is 25 or 465 or 587;
            return (smtp ? "SMTP" : text.Contains("FTP", StringComparison.OrdinalIgnoreCase) || port == 21 ? "FTP" : null, text);
        }

        return (null, text);
    }

    /// <summary>Printable ASCII only (anything else becomes a space), trimmed, at most 120 characters; null when nothing is left.</summary>
    private static string? Printable(ReadOnlySpan<byte> bytes)
    {
        var builder = new StringBuilder(Math.Min(bytes.Length, 120));
        foreach (var b in bytes)
        {
            if (builder.Length >= 120)
            {
                break;
            }

            builder.Append(b is >= 0x20 and < 0x7F ? (char)b : ' ');
        }

        var text = string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return text.Length == 0 ? null : OutboundSafety.CleanText(text, 120);
    }
}