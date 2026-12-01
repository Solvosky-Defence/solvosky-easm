using System.Net.Sockets;

using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using MimeKit;

using SolvoSky.Easm.Application.Notifications;

namespace SolvoSky.Easm.Infrastructure.Notifications;

/// <summary>
/// Sends one e-mail over SMTP (Brevo, or Mailpit locally) with MailKit. TLS is required except for the
/// Development-only <see cref="SmtpSecurity.None"/>; certificates are validated by the default MailKit rules.
/// Logs contain the outcome and an error code only – never the address list, subject, body or credentials.
/// </summary>
internal sealed partial class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(OutgoingEmail email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);
        var settings = options.Value;
        var smtp = settings.Smtp;

        using var message = new MimeMessage();
        message.From.Add(new MailboxAddress(Clean(settings.FromName), settings.FromAddress));
        message.To.Add(new MailboxAddress(Clean(email.ToName), email.ToAddress));
        message.Subject = Clean(email.Subject);
        message.Body = new BodyBuilder { HtmlBody = email.Html, TextBody = email.Text }.ToMessageBody();

        using var client = new SmtpClient { Timeout = Math.Clamp(smtp.TimeoutSeconds, 5, 120) * 1000 };
        try
        {
            var security = smtp.Security switch
            {
                SmtpSecurity.SslOnConnect => SecureSocketOptions.SslOnConnect,
                SmtpSecurity.None => SecureSocketOptions.None,
                _ => SecureSocketOptions.StartTls, // refuses to continue if the server does not offer STARTTLS
            };

            await client.ConnectAsync(smtp.Host, smtp.Port, security, cancellationToken);
            if (!string.IsNullOrWhiteSpace(smtp.Username))
            {
                await client.AuthenticateAsync(smtp.Username, smtp.Password ?? string.Empty, cancellationToken);
            }

            await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(quit: true, cancellationToken);
        }
        catch (Exception exception) when (ToCode(exception, cancellationToken) is { } code)
        {
            LogFailed(logger, code, ServerReply(exception));
            throw new EmailDeliveryException(code, exception);
        }
    }

    /// <summary>Short, secret-free reason stored on the outbox row and shown to the Super Admin.</summary>
    private static string? ToCode(Exception exception, CancellationToken cancellationToken) => exception switch
    {
        OperationCanceledException when cancellationToken.IsCancellationRequested => null, // shutdown: let it bubble
        AuthenticationException => "smtp_auth_failed",
        SslHandshakeException => "smtp_tls_failed",
        SmtpCommandException command => $"smtp_{(int)command.StatusCode}",
        SmtpProtocolException => "smtp_protocol_error",
        ServiceNotConnectedException => "smtp_not_connected",
        SocketException => "smtp_unreachable",
        TimeoutException or OperationCanceledException => "smtp_timeout",
        IOException => "smtp_io_error",
        _ => null,
    };

    /// <summary>
    /// The SMTP server's own reply (e.g. "535 5.7.8 Authentication failed" or "account not activated") for the
    /// operator. MailKit never puts the username, password or message body in these texts.
    /// </summary>
    private static string ServerReply(Exception exception)
    {
        var text = exception is AuthenticationException or SmtpCommandException or SmtpProtocolException or SslHandshakeException
            ? exception.Message
            : exception.GetType().Name;
        text = new string(text.Where(c => !char.IsControl(c)).ToArray());
        return text.Length <= 300 ? text : text[..300];
    }

    // Display names come from user data: no line breaks or control characters in headers.
    private static string Clean(string value) => new(value.Where(c => !char.IsControl(c)).ToArray());

    [LoggerMessage(Level = LogLevel.Warning, Message = "SMTP delivery failed: {Code} – server said: {ServerReply}")]
    private static partial void LogFailed(ILogger logger, string code, string serverReply);
}
