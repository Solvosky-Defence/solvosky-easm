using System.Globalization;
using System.Text;

using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Domain.Notifications;

namespace SolvoSky.Easm.Application.Notifications;

public sealed record InvitationEmailModel(
    EmailKind Kind,
    string RecipientName,
    string RecipientEmail,
    string OrganizationName,
    string RoleLabel,
    Uri LoginUrl,
    string TemporaryPassword,
    DateTimeOffset ExpiresAt,
    string? SubjectTag,
    string? SupportEmail = null);

/// <summary>
/// Invitation / credential e-mail (SRS FR-AUTH-06, SEC-IO-09) in the SolvoSky Defender look: light card, black and
/// red SOLVOSKY / DEFENDER wordmark, Inter, the app's colour tokens. Table layout with inline styles so it renders the
/// same in Gmail, Outlook and mobile clients.
/// Security: every dynamic value is HTML-encoded; the only link is the platform's own login page; no images, remote
/// fonts, scripts or tracking pixels; the subject never contains user input.
/// </summary>
public static class InvitationEmail
{
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    public static OutgoingEmail Render(InvitationEmailModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        EmailDesign.RequireWebUrl(model.LoginUrl, nameof(model));

        var content = Content.For(model);
        var tag = string.IsNullOrWhiteSpace(model.SubjectTag) ? string.Empty : $"{model.SubjectTag.Trim()} ";
        var subject = tag + content.Subject;
        return new OutgoingEmail(model.RecipientEmail, model.RecipientName, subject, Html(model, content, subject), Text(model, content));
    }

    /// <summary>Everything that changes with the kind of e-mail and the recipient's role.</summary>
    private sealed record Content(
        string Subject,
        string Badge,
        string Heading,
        string Intro,
        string Preheader,
        string Expires,
        string RoleNote,
        string Login)
    {
        public static Content For(InvitationEmailModel m)
        {
            var resend = m.Kind == EmailKind.CredentialResend;
            var expires = m.ExpiresAt.ToOffset(Ist).ToString("d MMM yyyy, h:mm tt 'IST'", CultureInfo.InvariantCulture);
            var roleNote = m.RoleLabel switch
            {
                "Org Admin" => $"As Org Admin you manage {m.OrganizationName}'s users, monitored assets and takedown requests.",
                "Analyst" => $"As Analyst you review findings, follow up threats and request takedowns for {m.OrganizationName}.",
                _ => $"You will have {m.RoleLabel} access to {m.OrganizationName}.",
            };

            return new Content(
                Subject: resend ? "Your new SolvoSky Defender sign-in details" : "You're invited to SolvoSky Defender",
                Badge: resend ? "Credentials reset" : "Secure invitation",
                Heading: resend ? "Your sign-in details were reset" : $"Welcome to {m.OrganizationName}",
                Intro: resend
                    ? $"New sign-in details were issued for your {m.RoleLabel} account at {m.OrganizationName}. Any earlier temporary password no longer works."
                    : $"You have been invited to join {m.OrganizationName} on SolvoSky Defender, the external attack surface management platform, as {m.RoleLabel}.",
                Preheader: resend
                    ? $"New temporary password for {m.OrganizationName} – valid until {expires}."
                    : $"Your {m.RoleLabel} access to {m.OrganizationName} is ready – sign in before {expires}.",
                Expires: expires,
                RoleNote: roleNote,
                Login: m.LoginUrl.AbsoluteUri);
        }
    }

    private static string Html(InvitationEmailModel m, Content c, string subject)
    {
        var e = (Func<string, string>)EmailDesign.E;
        var year = m.ExpiresAt.ToOffset(Ist).Year.ToString(CultureInfo.InvariantCulture);
        var details = $$"""
            <tr><td style="padding:20px 32px 0;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="border:1px solid {{EmailDesign.Border}};border-radius:10px;">
                <tr>
                  <td style="padding:12px 16px;font-size:12px;color:{{EmailDesign.Muted}};width:38%;border-bottom:1px solid {{EmailDesign.Border}};">Organization</td>
                  <td style="padding:12px 16px;font-size:14px;font-weight:600;border-bottom:1px solid {{EmailDesign.Border}};">{{e(m.OrganizationName)}}</td>
                </tr>
                <tr>
                  <td style="padding:12px 16px;font-size:12px;color:{{EmailDesign.Muted}};border-bottom:1px solid {{EmailDesign.Border}};">Role</td>
                  <td style="padding:12px 16px;font-size:14px;font-weight:600;border-bottom:1px solid {{EmailDesign.Border}};">{{e(m.RoleLabel)}}</td>
                </tr>
                <tr>
                  <td style="padding:12px 16px;font-size:12px;color:{{EmailDesign.Muted}};">Sign-in email</td>
                  <td style="padding:12px 16px;font-size:14px;font-family:{{EmailDesign.Mono}};word-break:break-all;">{{e(m.RecipientEmail)}}</td>
                </tr>
              </table>
            </td></tr>

            <tr><td style="padding:16px 32px 0;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:{{EmailDesign.Surface2}};border:1px dashed #d4d4d8;border-radius:10px;">
                <tr><td style="padding:18px 20px;">
                  <div style="font-size:10px;font-weight:700;letter-spacing:.12em;color:{{EmailDesign.Muted}};">TEMPORARY PASSWORD</div>
                  <div style="margin-top:8px;font-family:{{EmailDesign.Mono}};font-size:22px;font-weight:700;letter-spacing:.08em;color:{{EmailDesign.Foreground}};word-break:break-all;">{{e(m.TemporaryPassword)}}</div>
                  <div style="margin-top:10px;font-size:12px;color:{{EmailDesign.Muted}};">Valid until <strong style="color:{{EmailDesign.Foreground}};">{{e(c.Expires)}}</strong> &middot; works once</div>
                </td></tr>
              </table>
            </td></tr>
            """;

        var steps = EmailDesign.Steps(
            "What happens next",
            [
                ("Sign in", "Use your email and the temporary password above."),
                ("Choose your own password", $"At least {PasswordPolicy.MinLength} characters. The temporary password stops working."),
                ("Set up two-step verification", "Scan the QR code with an authenticator app (Google or Microsoft Authenticator) and keep your recovery codes safe."),
            ],
            c.RoleNote);

        var body = EmailDesign.Intro(c.Heading, m.RecipientName, c.Intro)
            + details
            + EmailDesign.Button(c.Login, "Sign in to SolvoSky Defender")
            + steps
            + EmailDesign.Notice(
                "SolvoSky will never ask for your password by phone, chat or email. If you did not expect this message, do not sign in &ndash; "
                + EmailDesign.Contact(m.SupportEmail) + ".");

        return EmailDesign.Shell(subject, c.Preheader, c.Badge, body, m.RecipientEmail, year);
    }

    private static string Text(InvitationEmailModel m, Content c)
    {
        var text = new StringBuilder()
            .AppendLine("SOLVOSKY DEFENDER")
            .AppendLine(c.Heading)
            .AppendLine()
            .AppendLine($"Hello {m.RecipientName},")
            .AppendLine()
            .AppendLine(c.Intro)
            .AppendLine()
            .AppendLine($"Organization: {m.OrganizationName}")
            .AppendLine($"Role: {m.RoleLabel}")
            .AppendLine($"Email: {m.RecipientEmail}")
            .AppendLine($"Temporary password: {m.TemporaryPassword}")
            .AppendLine($"Valid until: {c.Expires} (works once)")
            .AppendLine()
            .AppendLine($"Sign in: {c.Login}")
            .AppendLine()
            .AppendLine("What happens next")
            .AppendLine("1. Sign in with your email and the temporary password above.")
            .AppendLine($"2. Choose your own password (at least {PasswordPolicy.MinLength} characters).")
            .AppendLine("3. Set up two-step verification with an authenticator app and keep your recovery codes safe.")
            .AppendLine()
            .AppendLine(c.RoleNote)
            .AppendLine()
            .AppendLine("Security notice: SolvoSky will never ask for your password by phone, chat or email.")
            .Append("If you did not expect this message, do not sign in - contact your administrator")
            .AppendLine(string.IsNullOrWhiteSpace(m.SupportEmail) ? "." : $" or {m.SupportEmail.Trim()}.")
            .AppendLine()
            .AppendLine("SolvoSky Defender - External Attack Surface Management. This is an automated message.");
        return text.ToString().Replace("\r\n", "\n", StringComparison.Ordinal);
    }
}
