using System.Net.Mail;

namespace SolvoSky.Easm.Infrastructure.Notifications;

public enum SmtpSecurity
{
    /// <summary>Plain connection upgraded with STARTTLS; fails if the server does not offer TLS (port 587).</summary>
    StartTls,

    /// <summary>TLS from the first byte (port 465).</summary>
    SslOnConnect,

    /// <summary>No encryption. Development only (local Mailpit); refused in every other environment.</summary>
    None,
}

/// <summary>How e-mail leaves the server.</summary>
public enum EmailTransport
{
    /// <summary>SMTP (Brevo relay on 587/465, Mailpit locally).</summary>
    Smtp,

    /// <summary>
    /// Brevo's transactional e-mail API over HTTPS (port 443) – for hosts that block outbound SMTP ports, such as
    /// Render's free plan.
    /// </summary>
    BrevoApi,
}

/// <summary>
/// Section <c>Email</c> (docs/email.md). Off by default: then invitations keep the manual flow (temporary password
/// shown once in the CPanel). The SMTP username and password are secrets – user-secrets locally, secret store on
/// servers – and never belong in appsettings or git.
/// </summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public bool Enabled { get; set; }

    public string FromAddress { get; set; } = "no-reply@solvosky.in";

    public string FromName { get; set; } = "SolvoSky Defender";

    /// <summary>Optional help address shown in the e-mail's security notice (e.g. support@solvosky.in).</summary>
    public string? SupportAddress { get; set; }

    /// <summary>Optional subject prefix such as "[QA]" so test e-mails are easy to tell apart.</summary>
    public string? SubjectTag { get; set; }

    /// <summary>False only in automated tests, which run the sender step by step.</summary>
    public bool BackgroundProcessing { get; set; } = true;

    /// <summary>SMTP (default) or Brevo's HTTPS API.</summary>
    public EmailTransport Transport { get; set; } = EmailTransport.Smtp;

    public SmtpOptions Smtp { get; set; } = new();

    public BrevoApiOptions BrevoApi { get; set; } = new();

    /// <summary>Returns null when valid, otherwise the reason (startup refuses to continue).</summary>
    public static string? Validate(EmailOptions options, bool isDevelopment)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.Enabled)
        {
            return null;
        }

        var transport = options.Transport == EmailTransport.BrevoApi
            ? ValidateBrevoApi(options.BrevoApi)
            : ValidateSmtp(options.Smtp, isDevelopment);
        if (transport is not null)
        {
            return transport;
        }

        if (!IsPlainAddress(options.FromAddress))
        {
            return "Email:FromAddress must be a plain e-mail address.";
        }

        if (string.IsNullOrWhiteSpace(options.FromName) || options.FromName.Length > 100 || options.FromName.Any(char.IsControl))
        {
            return "Email:FromName must be 1–100 characters without control characters.";
        }

        if (!string.IsNullOrWhiteSpace(options.SupportAddress) && !IsPlainAddress(options.SupportAddress))
        {
            return "Email:SupportAddress must be a plain e-mail address.";
        }

        if (options.SubjectTag is { } tag && (tag.Length > 20 || tag.Any(char.IsControl)))
        {
            return "Email:SubjectTag must be at most 20 characters without control characters.";
        }

        return null;
    }

    private static string? ValidateBrevoApi(BrevoApiOptions api)
    {
        if (string.IsNullOrWhiteSpace(api.ApiKey) || api.ApiKey.Length > 200 || api.ApiKey.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
        {
            return "Email:BrevoApi:ApiKey is required when Email:Transport is BrevoApi.";
        }

        return api.TimeoutSeconds is < 5 or > 120 ? "Email:BrevoApi:TimeoutSeconds must be between 5 and 120." : null;
    }

    private static string? ValidateSmtp(SmtpOptions smtp, bool isDevelopment)
    {
        if (string.IsNullOrWhiteSpace(smtp.Host))
        {
            return "Email:Smtp:Host is required when Email:Enabled is true.";
        }

        if (smtp.Port is < 1 or > 65535)
        {
            return "Email:Smtp:Port must be between 1 and 65535.";
        }

        if (smtp.Security == SmtpSecurity.None && !isDevelopment)
        {
            return "Email:Smtp:Security=None is allowed in Development only. Use StartTls (port 587) or SslOnConnect (465).";
        }

        if (string.IsNullOrWhiteSpace(smtp.Username) != string.IsNullOrWhiteSpace(smtp.Password))
        {
            return "Email:Smtp:Username and Email:Smtp:Password must be set together.";
        }

        return !isDevelopment && string.IsNullOrWhiteSpace(smtp.Username)
            ? "Email:Smtp:Username and Password are required outside Development."
            : null;
    }

    private static bool IsPlainAddress(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 254 || value.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
        {
            return false;
        }

        try
        {
            return string.Equals(new MailAddress(value).Address, value, StringComparison.OrdinalIgnoreCase);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public sealed class SmtpOptions
{
    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    public SmtpSecurity Security { get; set; } = SmtpSecurity.StartTls;

    public string? Username { get; set; }

    public string? Password { get; set; }

    public int TimeoutSeconds { get; set; } = 30;
}

/// <summary>Brevo transactional e-mail API (https://api.brevo.com). The API key is a secret.</summary>
public sealed class BrevoApiOptions
{
    public string? ApiKey { get; set; }

    public int TimeoutSeconds { get; set; } = 20;
}