using System.Globalization;
using System.Text;

namespace SolvoSky.Easm.Application.Notifications;

public sealed record MfaResetEmailModel(
    string RecipientName,
    string RecipientEmail,
    string OrganizationName,
    Uri LoginUrl,
    DateTimeOffset ResetAt,
    string? SubjectTag,
    string? SupportEmail = null);

/// <summary>
/// Security notice after an administrator reset the user's authenticator (FR-AUTH-09, threat T23). It carries no
/// secret: it tells the person what happened and warns them if they did not ask for it.
/// </summary>
public static class MfaResetEmail
{
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    public const string Subject = "Your SolvoSky Defender two-step verification was reset";

    public static OutgoingEmail Render(MfaResetEmailModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        EmailDesign.RequireWebUrl(model.LoginUrl, nameof(model));

        var tag = string.IsNullOrWhiteSpace(model.SubjectTag) ? string.Empty : $"{model.SubjectTag.Trim()} ";
        var subject = tag + Subject;
        var when = model.ResetAt.ToOffset(Ist).ToString("d MMM yyyy, h:mm tt 'IST'", CultureInfo.InvariantCulture);
        var login = model.LoginUrl.AbsoluteUri;
        var intro = $"An administrator of {model.OrganizationName} reset the authenticator app for your SolvoSky Defender account on {when}. "
            + "You have been signed out on every device.";

        var steps = EmailDesign.Steps(
            "What happens next",
            [
                ("Sign in", "Use your email and your usual password."),
                ("Set up your authenticator again", "Scan the new QR code with your authenticator app. Old codes and recovery codes no longer work."),
                ("Save your new recovery codes", "Keep them somewhere safe in case you lose your phone again."),
            ],
            null);

        var body = EmailDesign.Intro("Two-step verification reset", model.RecipientName, intro)
            + EmailDesign.Button(login, "Sign in to SolvoSky Defender")
            + steps
            + EmailDesign.Notice(
                "If you did not ask for this, someone may be trying to take over your account. Do not sign in and "
                + EmailDesign.Contact(model.SupportEmail) + " immediately.");

        var html = EmailDesign.Shell(
            subject,
            "Your authenticator was reset – set up a new one at your next sign-in.",
            "Security notice",
            body,
            model.RecipientEmail,
            model.ResetAt.ToOffset(Ist).Year.ToString(CultureInfo.InvariantCulture));

        var text = new StringBuilder()
            .AppendLine("SOLVOSKY DEFENDER")
            .AppendLine("Two-step verification reset")
            .AppendLine()
            .AppendLine($"Hello {model.RecipientName},")
            .AppendLine()
            .AppendLine(intro)
            .AppendLine()
            .AppendLine($"Sign in: {login}")
            .AppendLine("At sign-in, set up your authenticator app again and save the new recovery codes. Old codes no longer work.")
            .AppendLine()
            .Append("If you did not ask for this, someone may be trying to take over your account. Do not sign in and contact your administrator")
            .AppendLine(string.IsNullOrWhiteSpace(model.SupportEmail) ? " immediately." : $" or {model.SupportEmail.Trim()} immediately.")
            .AppendLine()
            .AppendLine("SolvoSky Defender - External Attack Surface Management. This is an automated message.")
            .ToString()
            .Replace("\r\n", "\n", StringComparison.Ordinal);

        return new OutgoingEmail(model.RecipientEmail, model.RecipientName, subject, html, text);
    }
}