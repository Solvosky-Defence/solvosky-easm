using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.MailShield.MailSecurity;

internal sealed record StartTlsResult(string Host, string Status, string Tone, string Detail);

/// <summary>
/// Light STARTTLS check of one MX host on port 25: greeting, EHLO, STARTTLS, TLS handshake, QUIT. No mail command
/// (MAIL FROM / RCPT TO / DATA) is ever sent. The connection goes only to the public addresses both resolvers
/// proved for the host; replies are read line by line with hard size and time limits. Many networks block outgoing
/// port 25 – that gives "Not tested", never a finding against the domain.
/// </summary>
internal static class SmtpStartTlsProbe
{
    private const int SmtpPort = 25;
    private const int MaxLineLength = 1000;
    private const int MaxReplyLines = 64;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public static async Task<StartTlsResult> ProbeAsync(string host, IReadOnlyList<IPAddress> addresses, string heloName, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        Stream? stream = null;
        try
        {
            stream = await OutboundSafety.ConnectPublicAsync(new DnsEndPoint(host, SmtpPort), [SmtpPort], addresses, timeout.Token).ConfigureAwait(false);
            var greeting = await ReadReplyAsync(stream, timeout.Token).ConfigureAwait(false);
            if (greeting.Code != 220)
            {
                return new StartTlsResult(host, "Not tested", Tone.Neutral, $"Server greeting {greeting.Code}");
            }

            await WriteAsync(stream, $"EHLO {heloName}", timeout.Token).ConfigureAwait(false);
            var ehlo = await ReadReplyAsync(stream, timeout.Token).ConfigureAwait(false);
            if (ehlo.Code != 250)
            {
                return new StartTlsResult(host, "Not tested", Tone.Neutral, $"EHLO refused ({ehlo.Code})");
            }

            if (!ehlo.Lines.Any(l => l.Length > 4 && l[4..].Trim().Equals("STARTTLS", StringComparison.OrdinalIgnoreCase)))
            {
                await WriteAsync(stream, "QUIT", timeout.Token).ConfigureAwait(false);
                return new StartTlsResult(host, "Not offered", Tone.Bad, "STARTTLS is not offered: mail to this server travels unencrypted.");
            }

            await WriteAsync(stream, "STARTTLS", timeout.Token).ConfigureAwait(false);
            var ready = await ReadReplyAsync(stream, timeout.Token).ConfigureAwait(false);
            if (ready.Code != 220)
            {
                return new StartTlsResult(host, "Not offered", Tone.Bad, $"STARTTLS advertised but refused ({ready.Code}).");
            }

            var errors = SslPolicyErrors.None;
            X509Certificate2? certificate = null;
            using var tls = new SslStream(stream, leaveInnerStreamOpen: true);
            await tls.AuthenticateAsClientAsync(
                new SslClientAuthenticationOptions
                {
                    TargetHost = host,
                    // Only observed, never trusted for anything: we send nothing but QUIT over this connection.
                    RemoteCertificateValidationCallback = (_, cert, _, policyErrors) =>
                    {
                        errors = policyErrors;
                        certificate = cert is null ? null : X509CertificateLoader.LoadCertificate(cert.GetRawCertData());
                        return true;
                    },
                },
                timeout.Token).ConfigureAwait(false);

            var protocol = tls.SslProtocol.ToString().Replace("Tls", "TLS ", StringComparison.Ordinal).Replace("TLS 13", "TLS 1.3", StringComparison.Ordinal).Replace("TLS 12", "TLS 1.2", StringComparison.Ordinal);
            await WriteAsync(tls, "QUIT", timeout.Token).ConfigureAwait(false);

            var issuer = certificate is null ? "unknown issuer" : OutboundSafety.CleanText(certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: true), 100);
            var expires = certificate?.NotAfter.ToUniversalTime().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            certificate?.Dispose();
            return errors == SslPolicyErrors.None
                ? new StartTlsResult(host, "Supported", Tone.Good, $"{protocol} · certificate by {issuer}, valid until {expires}.")
                : new StartTlsResult(host, "Invalid certificate", Tone.Warn, $"{protocol} · certificate problem ({errors}) · issued by {issuer}.");
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException or System.Net.Sockets.SocketException
            or System.Security.Authentication.AuthenticationException or InvalidDataException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return new StartTlsResult(host, "Not tested", Tone.Neutral, "Port 25 could not be reached from the scanner (often blocked by the scanner's network).");
        }
        finally
        {
            if (stream is not null)
            {
                await stream.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private sealed record Reply(int Code, IReadOnlyList<string> Lines);

    private static async Task WriteAsync(Stream stream, string command, CancellationToken cancellationToken)
    {
        await stream.WriteAsync(Encoding.ASCII.GetBytes(command + "\r\n"), cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Reads one SMTP reply ("250-…" lines ending with "250 …"), bounded in size.</summary>
    private static async Task<Reply> ReadReplyAsync(Stream stream, CancellationToken cancellationToken)
    {
        var lines = new List<string>();
        var line = new StringBuilder();
        var buffer = new byte[1];
        while (lines.Count < MaxReplyLines)
        {
            var read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                throw new IOException("Connection closed.");
            }

            var c = (char)buffer[0];
            if (c == '\n')
            {
                var text = line.ToString().TrimEnd('\r');
                line.Clear();
                if (text.Length < 3 || !int.TryParse(text.AsSpan(0, 3), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var code))
                {
                    throw new InvalidDataException("Not an SMTP reply.");
                }

                lines.Add(text);
                if (text.Length == 3 || text[3] == ' ')
                {
                    return new Reply(code, lines);
                }
            }
            else if (line.Length < MaxLineLength)
            {
                line.Append(c);
            }
            else
            {
                throw new InvalidDataException("SMTP line too long.");
            }
        }

        throw new InvalidDataException("SMTP reply too long.");
    }
}
