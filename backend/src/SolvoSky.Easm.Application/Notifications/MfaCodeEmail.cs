using System.Globalization;
using System.Text;

namespace SolvoSky.Easm.Application.Notifications;

public sealed record MfaCodeEmailModel(
    string RecipientName,
    string RecipientEmail,
    string Code,
    DateTimeOffset ExpiresAt,
    string? SubjectTag,
    string? SupportEmail = null);

/// <summary>
/// One-time code for "Lost your authenticator?" (10 minutes, single use). No link: the code is typed into the sign-in
/// page that asked for it, so a forwarded or phished e-mail cannot be used by clicking.
/// </summary>
public static class MfaCodeEmail
{
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    public const string Subject = "Your SolvoSky Defender verification code";

    public static OutgoingEmail Render(MfaCodeEmailModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (model.Code.Length != 6 || !model.Code.All(char.IsAsciiDigit))
        {
            throw new ArgumentException("The code must be 6 digits.", nameof(model));
        }

        var tag = string.IsNullOrWhiteSpace(model.SubjectTag) ? string.Empty : $"{model.SubjectTag.Trim()} ";
        var subject = tag + Subject;
        var expires = model.ExpiresAt.ToOffset(Ist).ToString("h:mm tt 'IST'", CultureInfo.InvariantCulture);
        var spaced = $"{model.Code[..3]} {model.Code[3..]}";
        var intro = "You asked to set up a new authenticator app because you lost access to the old one. Enter this code on the sign-in page.";

        var codeBlock = $$"""
            <tr><td style="padding:20px 32px 0;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:{{EmailDesign.Surface2}};border:1px dashed #d4d4d8;border-radius:10px;">
                <tr><td align="center" style="padding:20px;">
                  <div style="font-size:10px;font-weight:700;letter-spacing:.12em;color:{{EmailDesign.Muted}};">VERIFICATION CODE</div>
                  <div style="margin-top:8px;font-family:{{EmailDesign.Mono}};font-size:32px;font-weight:700;letter-spacing:.2em;color:{{EmailDesign.Foreground}};">{{EmailDesign.E(spaced)}}</div>
                  <div style="margin-top:10px;font-size:12px;color:{{EmailDesign.Muted}};">Valid until <strong style="color:{{EmailDesign.Foreground}};">{{EmailDesign.E(expires)}}</strong> &middot; works once</div>
                </td></tr>
              </table>
            </td></tr>
            """;

        var body = EmailDesign.Intro("Your verification code", model.RecipientName, intro)
            + codeBlock
            + EmailDesign.Steps(
                "What happens next",
                [
                    ("Enter the code", "On the sign-in page that asked for it."),
                    ("Set up your authenticator", "Scan the new QR code. Your old authenticator and recovery codes stop working, and you are signed out on other devices."),
                ],
                null)
            + EmailDesign.Notice(
                "Never share this code. SolvoSky staff will never ask for it. If you did not ask for it, someone knows your password: "
                + "change it now and " + EmailDesign.Contact(model.SupportEmail) + ".");

        var html = EmailDesign.Shell(
            subject,
            $"Your code is {spaced} – valid for 10 minutes.",
            "Verification code",
            body,
            model.RecipientEmail,
            model.ExpiresAt.ToOffset(Ist).Year.ToString(CultureInfo.InvariantCulture));

        var text = new StringBuilder()
            .AppendLine("SOLVOSKY DEFENDER")
            .AppendLine("Your verification code")
            .AppendLine()
            .AppendLine($"Hello {model.RecipientName},")
            .AppendLine()
            .AppendLine(intro)
            .AppendLine()
            .AppendLine($"Verification code: {model.Code}")
            .AppendLine($"Valid until: {expires} (works once)")
            .AppendLine()
            .Append("Never share this code. If you did not ask for it, someone knows your password: change it now and contact your administrator")
            .AppendLine(string.IsNullOrWhiteSpace(model.SupportEmail) ? "." : $" or {model.SupportEmail.Trim()}.")
            .AppendLine()
            .AppendLine("SolvoSky Defender - External Attack Surface Management. This is an automated message.")
            .ToString()
            .Replace("\r\n", "\n", StringComparison.Ordinal);

        return new OutgoingEmail(model.RecipientEmail, model.RecipientName, subject, html, text);
    }
}