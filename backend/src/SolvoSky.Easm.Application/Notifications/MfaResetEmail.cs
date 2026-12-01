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
/// Security notice after the user's authenticator was reset with an e-mailed code (FR-AUTH-09, threat T23). It carries
/// no secret: it tells the person what happened and warns them if they did not do it.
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
        var intro = $"The authenticator app for your SolvoSky Defender account at {model.OrganizationName} was replaced on {when}, "
            + "using a code sent to this email address. You have been signed out on every other device.";

        var steps = EmailDesign.Steps(
            "What happens next",
            [
                ("Finish the set-up", "If you have not yet, scan the new QR code at your next sign-in."),
                ("Save your new recovery codes", "Old codes and recovery codes no longer work. Keep the new ones somewhere safe."),
            ],
            null);

        var body = EmailDesign.Intro("Two-step verification reset", model.RecipientName, intro)
            + EmailDesign.Button(login, "Sign in to SolvoSky Defender")
            + steps
            + EmailDesign.Notice(
                "If this was not you, someone may be trying to take over your account. Change your password and your email password, and "
                + EmailDesign.Contact(model.SupportEmail) + " immediately.");

        var html = EmailDesign.Shell(
            subject,
            "Your authenticator app was replaced. If this was not you, act now.",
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
            .AppendLine("Old authenticator codes and recovery codes no longer work. Save the new recovery codes somewhere safe.")
            .AppendLine()
            .Append("If this was not you, someone may be trying to take over your account. Change your password and your email password, and contact your administrator")
            .AppendLine(string.IsNullOrWhiteSpace(model.SupportEmail) ? " immediately." : $" or {model.SupportEmail.Trim()} immediately.")
            .AppendLine()
            .AppendLine("SolvoSky Defender - External Attack Surface Management. This is an automated message.")
            .ToString()
            .Replace("\r\n", "\n", StringComparison.Ordinal);

        return new OutgoingEmail(model.RecipientEmail, model.RecipientName, subject, html, text);
    }
}