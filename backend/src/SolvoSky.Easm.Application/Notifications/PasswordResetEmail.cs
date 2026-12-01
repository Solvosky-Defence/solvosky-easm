using System.Globalization;
using System.Text;

using SolvoSky.Easm.Application.Identity;

namespace SolvoSky.Easm.Application.Notifications;

public sealed record PasswordResetEmailModel(
    string RecipientName,
    string RecipientEmail,
    string OrganizationName,
    Uri ResetUrl,
    DateTimeOffset ExpiresAt,
    string? SubjectTag,
    string? SupportEmail = null);

/// <summary>
/// "Forgot password" e-mail (FR-AUTH-07, SEC-AUTH-09) in the shared SolvoSky design. The reset link carries the token
/// in the URL fragment (#token=…), so it is never sent to a server or leaked through the Referer header.
/// </summary>
public static class PasswordResetEmail
{
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    public const string Subject = "Reset your SolvoSky Defender password";

    public static OutgoingEmail Render(PasswordResetEmailModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        EmailDesign.RequireWebUrl(model.ResetUrl, nameof(model));

        var tag = string.IsNullOrWhiteSpace(model.SubjectTag) ? string.Empty : $"{model.SubjectTag.Trim()} ";
        var subject = tag + Subject;
        var expires = model.ExpiresAt.ToOffset(Ist).ToString("d MMM yyyy, h:mm tt 'IST'", CultureInfo.InvariantCulture);
        var minutes = (int)Math.Round(Domain.Identity.PasswordResetToken.Lifetime.TotalMinutes);
        var url = model.ResetUrl.AbsoluteUri;
        var intro = $"We received a request to reset the password of your SolvoSky Defender account at {model.OrganizationName}. "
            + $"Use the button below within {minutes} minutes. The link works once.";

        var expiry = $$"""
            <tr><td style="padding:20px 32px 0;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="border:1px solid {{EmailDesign.Border}};border-radius:10px;">
                <tr>
                  <td style="padding:12px 16px;font-size:12px;color:{{EmailDesign.Muted}};width:38%;border-bottom:1px solid {{EmailDesign.Border}};">Account</td>
                  <td style="padding:12px 16px;font-size:14px;font-family:{{EmailDesign.Mono}};word-break:break-all;border-bottom:1px solid {{EmailDesign.Border}};">{{EmailDesign.E(model.RecipientEmail)}}</td>
                </tr>
                <tr>
                  <td style="padding:12px 16px;font-size:12px;color:{{EmailDesign.Muted}};">Link valid until</td>
                  <td style="padding:12px 16px;font-size:14px;font-weight:600;">{{EmailDesign.E(expires)}} &middot; single use</td>
                </tr>
              </table>
            </td></tr>
            """;

        var steps = EmailDesign.Steps(
            "What happens next",
            [
                ("Choose a new password", $"At least {PasswordPolicy.MinLength} characters, different from passwords you use elsewhere."),
                ("You are signed out everywhere", "Every open session ends, on all devices."),
                ("Sign in again", "Use your new password and the 6-digit code from your authenticator app – the reset does not change it."),
            ],
            null);

        var body = EmailDesign.Intro("Reset your password", model.RecipientName, intro)
            + expiry
            + EmailDesign.Button(url, "Choose a new password")
            + steps
            + EmailDesign.Notice(
                "If you did not ask for this, you can ignore this e-mail &ndash; your password stays the same. "
                + "If it keeps happening, " + EmailDesign.Contact(model.SupportEmail) + ". SolvoSky will never ask for your password.");

        var html = EmailDesign.Shell(
            subject,
            $"Reset link for your SolvoSky Defender account – valid for {minutes} minutes.",
            "Password reset",
            body,
            model.RecipientEmail,
            model.ExpiresAt.ToOffset(Ist).Year.ToString(CultureInfo.InvariantCulture));

        var text = new StringBuilder()
            .AppendLine("SOLVOSKY DEFENDER")
            .AppendLine("Reset your password")
            .AppendLine()
            .AppendLine($"Hello {model.RecipientName},")
            .AppendLine()
            .AppendLine(intro)
            .AppendLine()
            .AppendLine($"Reset link: {url}")
            .AppendLine($"Valid until: {expires} (single use)")
            .AppendLine()
            .AppendLine("After the reset every open session ends. Sign in again with your new password and your authenticator code.")
            .AppendLine()
            .Append("If you did not ask for this, ignore this e-mail - your password stays the same. If it keeps happening, contact your administrator")
            .AppendLine(string.IsNullOrWhiteSpace(model.SupportEmail) ? "." : $" or {model.SupportEmail.Trim()}.")
            .AppendLine()
            .AppendLine("SolvoSky Defender - External Attack Surface Management. This is an automated message.")
            .ToString()
            .Replace("\r\n", "\n", StringComparison.Ordinal);

        return new OutgoingEmail(model.RecipientEmail, model.RecipientName, subject, html, text);
    }
}
