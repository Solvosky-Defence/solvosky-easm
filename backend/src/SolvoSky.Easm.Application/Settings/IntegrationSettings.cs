using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Application.Notifications;

namespace SolvoSky.Easm.Application.Settings;

// Providers & e-mail tab (SRS FR-INT-04, first part): which outside services have a key, and a test for each. Keys are
// never shown, returned or changed here; they stay in the server's secret store.

/// <param name="Setting">Name of the server setting that holds the key (never its value).</param>
public sealed record ProviderDto(string Code, string Name, string UsedFor, string Setting, bool Configured);

/// <param name="Transport">"Brevo API" or "SMTP".</param>
public sealed record EmailStatusDto(bool Enabled, string Transport, string FromAddress);

public sealed record IntegrationsDto(IReadOnlyList<ProviderDto> Providers, EmailStatusDto Email);

/// <param name="Message">Plain sentence for the Super Admin; never contains a key or a raw server answer.</param>
public sealed record IntegrationTestResult(bool Ok, string Message);

/// <summary>Outside services as this server sees them (implemented in Infrastructure).</summary>
public interface IIntegrations
{
    IReadOnlyList<ProviderDto> Providers { get; }

    EmailStatusDto Email { get; }

    /// <summary>Optional subject prefix of this environment, such as "[QA]".</summary>
    string? EmailSubjectTag { get; }

    /// <summary>One harmless request to the provider with the configured key.</summary>
    Task<IntegrationTestResult> TestAsync(string providerCode, CancellationToken cancellationToken);
}

public sealed class GetIntegrationsHandler(IIntegrations integrations)
{
    public IntegrationsDto Handle() => new(integrations.Providers, integrations.Email);
}

public sealed class TestProviderHandler(IIntegrations integrations, IAdminStore store, AdminContext context)
{
    public async Task<IntegrationTestResult> HandleAsync(string providerCode, CancellationToken cancellationToken)
    {
        var provider = integrations.Providers.SingleOrDefault(p => p.Code == providerCode) ?? throw new NotFoundException("provider");
        if (!provider.Configured)
        {
            return new IntegrationTestResult(false, $"No key is set. Add {provider.Setting} to the server's secrets and restart the API.");
        }

        var result = await integrations.TestAsync(provider.Code, cancellationToken);
        context.Audit(null, "provider.tested", $"Connection test: {provider.Name} – {(result.Ok ? "connected" : "failed")}", "provider");
        await store.SaveChangesAsync(cancellationToken);
        return result;
    }
}

/// <summary>Sends a test e-mail to the signed-in Super Admin. The address cannot be chosen, so this never mails anyone else.</summary>
public sealed class SendTestEmailHandler(
    IIntegrations integrations,
    IEmailSender sender,
    IAuthStore users,
    ICurrentUser currentUser,
    IAdminStore store,
    AdminContext context)
{
    public async Task<IntegrationTestResult> HandleAsync(CancellationToken cancellationToken)
    {
        if (!integrations.Email.Enabled)
        {
            return new IntegrationTestResult(false, "E-mail is switched off on this server (Email__Enabled).");
        }

        var user = await users.FindUserByIdAsync(currentUser.UserId ?? throw new ForbiddenException(), cancellationToken) ?? throw new ForbiddenException();
        var result = new IntegrationTestResult(true, $"Test e-mail accepted for delivery to {user.Email}. Check the inbox and the spam folder.");
        try
        {
            await sender.SendAsync(TestEmail.Render(user.DisplayName, user.Email, context.Now, integrations.EmailSubjectTag), cancellationToken);
        }
        catch (EmailDeliveryException exception)
        {
            result = new IntegrationTestResult(false, Explain(exception.Code));
        }

        context.Audit(null, "email.tested", $"Test e-mail to {user.Email}: {(result.Ok ? "accepted" : "failed")}", "email");
        await store.SaveChangesAsync(cancellationToken);
        return result;
    }

    private static string Explain(string code) => code switch
    {
        "brevo_auth_failed" => "Brevo rejected the API key. Check Email__BrevoApi__ApiKey and the authorised IP addresses in Brevo.",
        "brevo_rate_limited" => "Brevo's sending limit is reached. Try again later.",
        "brevo_400" => "Brevo refused the message. Check that the sender address is verified in Brevo.",
        "brevo_timeout" or "brevo_unreachable" => "Brevo could not be reached. Try again in a few minutes.",
        "smtp_auth_failed" => "The mail server rejected the username or password.",
        "smtp_tls_failed" => "No secure connection to the mail server could be made.",
        "smtp_timeout" or "smtp_unreachable" => "The mail server could not be reached. Many hosts, such as Render's free plan, block SMTP ports.",
        _ => $"The e-mail could not be sent ({code}).",
    };
}