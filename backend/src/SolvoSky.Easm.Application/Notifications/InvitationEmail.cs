using System.Globalization;
using System.Net;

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
    string? SubjectTag);

/// <summary>
/// Invitation / credential e-mail (SRS FR-AUTH-06, SEC-IO-09). Every dynamic value is HTML-encoded; the only link is
/// the platform's own login page; no images, scripts or tracking pixels. The subject never contains user input.
/// </summary>
public static class InvitationEmail
{
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    public static OutgoingEmail Render(InvitationEmailModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (!model.LoginUrl.IsAbsoluteUri || model.LoginUrl.Scheme is not ("https" or "http"))
        {
            throw new ArgumentException("The login link must be an absolute http(s) URL.", nameof(model));
        }

        var resend = model.Kind == EmailKind.CredentialResend;
        var tag = string.IsNullOrWhiteSpace(model.SubjectTag) ? string.Empty : $"{model.SubjectTag.Trim()} ";
        var subject = tag + (resend ? "Your new SolvoSky Defender sign-in details" : "You're invited to SolvoSky Defender");
        var expires = model.ExpiresAt.ToOffset(Ist).ToString("d MMM yyyy, h:mm tt 'IST'", CultureInfo.InvariantCulture);
        var login = model.LoginUrl.AbsoluteUri;

        var intro = resend
            ? $"New sign-in details were issued for your {model.RoleLabel} account at {model.OrganizationName}. Any earlier temporary password no longer works."
            : $"You have been invited to join {model.OrganizationName} on SolvoSky Defender as {model.RoleLabel}.";

        var text = string.Join(
            "\n",
            $"Hello {model.RecipientName},",
            string.Empty,
            intro,
            string.Empty,
            $"Sign-in page: {login}",
            $"Email: {model.RecipientEmail}",
            $"Temporary password: {model.TemporaryPassword}",
            $"Valid until: {expires} (single use)",
            string.Empty,
            "At first sign-in you will choose your own password and set up an authenticator app.",
            string.Empty,
            "If you did not expect this email, ignore it and tell your administrator. SolvoSky never asks for your password by phone or email.",
            string.Empty,
            "SolvoSky Defender");

        var e = (string value) => WebUtility.HtmlEncode(value);
        var html = $$"""
            <!DOCTYPE html>
            <html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>{{e(subject)}}</title></head>
            <body style="margin:0;padding:0;background:#f4f5f7;font-family:Segoe UI,Arial,sans-serif;color:#111827;">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f4f5f7;padding:24px 0;">
            <tr><td align="center">
            <table role="presentation" width="560" cellpadding="0" cellspacing="0" style="max-width:560px;width:100%;background:#ffffff;border-radius:12px;border:1px solid #e5e7eb;">
            <tr><td style="background:#0b0d12;border-radius:12px 12px 0 0;padding:20px 28px;color:#ffffff;font-size:18px;font-weight:700;letter-spacing:.5px;">SOLVOSKY <span style="color:#ef4444;">DEFENDER</span></td></tr>
            <tr><td style="padding:28px;">
            <p style="margin:0 0 12px;font-size:15px;">Hello {{e(model.RecipientName)}},</p>
            <p style="margin:0 0 20px;font-size:15px;line-height:1.5;">{{e(intro)}}</p>
            <table role="presentation" cellpadding="0" cellspacing="0" style="width:100%;background:#f9fafb;border:1px solid #e5e7eb;border-radius:8px;">
            <tr><td style="padding:14px 16px;font-size:13px;color:#6b7280;">Email</td><td style="padding:14px 16px;font-size:14px;font-family:Consolas,monospace;">{{e(model.RecipientEmail)}}</td></tr>
            <tr><td style="padding:0 16px 14px;font-size:13px;color:#6b7280;">Temporary password</td><td style="padding:0 16px 14px;font-size:16px;font-weight:700;font-family:Consolas,monospace;">{{e(model.TemporaryPassword)}}</td></tr>
            <tr><td style="padding:0 16px 14px;font-size:13px;color:#6b7280;">Valid until</td><td style="padding:0 16px 14px;font-size:14px;">{{e(expires)}} · single use</td></tr>
            </table>
            <p style="margin:24px 0;"><a href="{{e(login)}}" style="display:inline-block;background:#dc2626;color:#ffffff;text-decoration:none;font-weight:600;padding:12px 22px;border-radius:8px;">Sign in to SolvoSky</a></p>
            <p style="margin:0 0 8px;font-size:13px;line-height:1.5;color:#374151;">At first sign-in you will choose your own password and set up an authenticator app.</p>
            <p style="margin:0;font-size:12px;line-height:1.5;color:#6b7280;">If you did not expect this email, ignore it and tell your administrator. SolvoSky never asks for your password by phone or email.</p>
            </td></tr>
            <tr><td style="padding:16px 28px;border-top:1px solid #e5e7eb;font-size:11px;color:#9ca3af;">SolvoSky Defender · External Attack Surface Management · This is an automated message.</td></tr>
            </table>
            </td></tr></table>
            </body></html>
            """;

        return new OutgoingEmail(model.RecipientEmail, model.RecipientName, subject, html, text);
    }
}
