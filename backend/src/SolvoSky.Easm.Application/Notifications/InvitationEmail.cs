using System.Globalization;
using System.Net;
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

    // Design tokens from frontend/src/index.css (light theme – the sign-in card is always light).
    private const string Background = "#f5f5f6";
    private const string Surface = "#ffffff";
    private const string Surface2 = "#f4f4f5";
    private const string Foreground = "#0a0a0b";
    private const string Muted = "#5b5b66";
    private const string Border = "#e4e4e7";
    private const string Primary = "#c8161e";
    private const string Brand = "#e02028";
    private const string Amber = "#b45309";
    private const string Font = "'Inter','Segoe UI',Roboto,Helvetica,Arial,sans-serif";
    private const string Mono = "'JetBrains Mono',Consolas,'Courier New',monospace";

    public static OutgoingEmail Render(InvitationEmailModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (!model.LoginUrl.IsAbsoluteUri || model.LoginUrl.Scheme is not ("https" or "http"))
        {
            throw new ArgumentException("The login link must be an absolute http(s) URL.", nameof(model));
        }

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

    private static string E(string value) => WebUtility.HtmlEncode(value);

    private static string Html(InvitationEmailModel m, Content c, string subject)
    {
        var support = string.IsNullOrWhiteSpace(m.SupportEmail)
            ? "contact your administrator"
            : $"contact your administrator or <span style=\"color:{Foreground};font-weight:600;\">{E(m.SupportEmail.Trim())}</span>";
        var year = m.ExpiresAt.ToOffset(Ist).Year.ToString(CultureInfo.InvariantCulture);

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width,initial-scale=1">
            <meta name="color-scheme" content="light">
            <meta name="supported-color-schemes" content="light">
            <title>{{E(subject)}}</title>
            </head>
            <body style="margin:0;padding:0;background:{{Background}};font-family:{{Font}};color:{{Foreground}};-webkit-text-size-adjust:100%;">
            <div style="display:none;max-height:0;overflow:hidden;opacity:0;color:transparent;">{{E(c.Preheader)}}</div>
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:{{Background}};">
            <tr><td align="center" style="padding:32px 12px;">

            <table role="presentation" width="600" cellpadding="0" cellspacing="0" style="width:100%;max-width:600px;background:{{Surface}};border:1px solid {{Border}};border-radius:14px;overflow:hidden;">
            <tr><td style="height:4px;background:{{Primary}};font-size:0;line-height:0;">&nbsp;</td></tr>

            <tr><td style="padding:24px 32px;border-bottom:1px solid {{Border}};">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0"><tr>
                <td style="vertical-align:middle;">
                  <div style="font-size:19px;font-weight:800;letter-spacing:.05em;color:{{Foreground}};line-height:1;">SOLVO<span style="color:{{Brand}};">SKY</span></div>
                  <div style="margin-top:5px;font-size:9px;font-weight:600;letter-spacing:.42em;color:{{Muted}};line-height:1;">DEFENDER</div>
                </td>
                <td align="right" style="vertical-align:middle;">
                  <span style="display:inline-block;padding:5px 10px;border-radius:999px;background:#fdecec;color:{{Primary}};font-size:11px;font-weight:600;letter-spacing:.02em;">{{E(c.Badge)}}</span>
                </td>
              </tr></table>
            </td></tr>

            <tr><td style="padding:32px 32px 8px;">
              <h1 style="margin:0 0 14px;font-size:22px;line-height:1.3;font-weight:700;color:{{Foreground}};">{{E(c.Heading)}}</h1>
              <p style="margin:0 0 12px;font-size:15px;line-height:1.6;">Hello {{E(m.RecipientName)}},</p>
              <p style="margin:0;font-size:15px;line-height:1.6;color:#27272a;">{{E(c.Intro)}}</p>
            </td></tr>

            <tr><td style="padding:20px 32px 0;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="border:1px solid {{Border}};border-radius:10px;">
                <tr>
                  <td style="padding:12px 16px;font-size:12px;color:{{Muted}};width:38%;border-bottom:1px solid {{Border}};">Organization</td>
                  <td style="padding:12px 16px;font-size:14px;font-weight:600;border-bottom:1px solid {{Border}};">{{E(m.OrganizationName)}}</td>
                </tr>
                <tr>
                  <td style="padding:12px 16px;font-size:12px;color:{{Muted}};border-bottom:1px solid {{Border}};">Role</td>
                  <td style="padding:12px 16px;font-size:14px;font-weight:600;border-bottom:1px solid {{Border}};">{{E(m.RoleLabel)}}</td>
                </tr>
                <tr>
                  <td style="padding:12px 16px;font-size:12px;color:{{Muted}};">Sign-in email</td>
                  <td style="padding:12px 16px;font-size:14px;font-family:{{Mono}};word-break:break-all;">{{E(m.RecipientEmail)}}</td>
                </tr>
              </table>
            </td></tr>

            <tr><td style="padding:16px 32px 0;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:{{Surface2}};border:1px dashed #d4d4d8;border-radius:10px;">
                <tr><td style="padding:18px 20px;">
                  <div style="font-size:10px;font-weight:700;letter-spacing:.12em;color:{{Muted}};">TEMPORARY PASSWORD</div>
                  <div style="margin-top:8px;font-family:{{Mono}};font-size:22px;font-weight:700;letter-spacing:.08em;color:{{Foreground}};word-break:break-all;">{{E(m.TemporaryPassword)}}</div>
                  <div style="margin-top:10px;font-size:12px;color:{{Muted}};">Valid until <strong style="color:{{Foreground}};">{{E(c.Expires)}}</strong> &middot; works once</div>
                </td></tr>
              </table>
            </td></tr>

            <tr><td align="center" style="padding:28px 32px 6px;">
              <table role="presentation" cellpadding="0" cellspacing="0"><tr>
                <td style="border-radius:10px;background:{{Primary}};">
                  <a href="{{E(c.Login)}}" style="display:inline-block;padding:14px 30px;font-size:15px;font-weight:600;color:#ffffff;text-decoration:none;border-radius:10px;">Sign in to SolvoSky Defender</a>
                </td>
              </tr></table>
              <p style="margin:12px 0 0;font-size:12px;color:{{Muted}};">Or open {{E(c.Login)}}</p>
            </td></tr>

            <tr><td style="padding:24px 32px 0;">
              <div style="font-size:13px;font-weight:700;margin-bottom:12px;">What happens next</div>
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0">
                {{Step(1, "Sign in", "Use your email and the temporary password above.")}}
                {{Step(2, "Choose your own password", $"At least {PasswordPolicy.MinLength} characters. The temporary password stops working.")}}
                {{Step(3, "Set up two-step verification", "Scan the QR code with an authenticator app (Google or Microsoft Authenticator) and keep your recovery codes safe.")}}
              </table>
              <p style="margin:8px 0 0;font-size:13px;line-height:1.6;color:#27272a;">{{E(c.RoleNote)}}</p>
            </td></tr>

            <tr><td style="padding:24px 32px 32px;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#fff8eb;border-left:3px solid {{Amber}};border-radius:6px;">
                <tr><td style="padding:12px 16px;font-size:12px;line-height:1.6;color:#3f3f46;">
                  <strong style="color:{{Amber}};">Security notice.</strong> SolvoSky will never ask for your password by phone, chat or email.
                  If you did not expect this message, do not sign in &ndash; {{support}}.
                </td></tr>
              </table>
            </td></tr>

            <tr><td style="padding:18px 32px;background:{{Surface2}};border-top:1px solid {{Border}};font-size:11px;line-height:1.6;color:{{Muted}};">
              Sent to {{E(m.RecipientEmail)}} because an administrator gave you access to SolvoSky Defender.
              This is an automated message &ndash; replies are not monitored.<br>
              &copy; {{year}} SolvoSky &middot; External Attack Surface Management
            </td></tr>
            </table>

            </td></tr>
            </table>
            </body>
            </html>
            """;
    }

    private static string Step(int number, string title, string text) => $$"""
        <tr>
          <td style="width:30px;vertical-align:top;padding:0 0 12px;">
            <div style="width:22px;height:22px;border-radius:999px;background:#fdecec;color:{{Primary}};font-size:12px;font-weight:700;line-height:22px;text-align:center;">{{number}}</div>
          </td>
          <td style="vertical-align:top;padding:1px 0 12px;font-size:13px;line-height:1.5;color:#27272a;">
            <strong style="color:{{Foreground}};">{{E(title)}}</strong> &ndash; {{E(text)}}
          </td>
        </tr>
        """;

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
