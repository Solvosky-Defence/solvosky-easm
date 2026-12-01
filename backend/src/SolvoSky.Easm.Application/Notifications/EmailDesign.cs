using System.Net;

namespace SolvoSky.Easm.Application.Notifications;

/// <summary>
/// Shared look of every SolvoSky e-mail: light card, black and red SOLVOSKY / DEFENDER wordmark, Inter, the app's
/// colour tokens (frontend/src/index.css, light theme). Table layout with inline styles so Gmail, Outlook and mobile
/// clients render it the same. No images, remote fonts, scripts or tracking pixels.
/// Callers pass already-encoded HTML fragments; use <see cref="E"/> for every dynamic value.
/// </summary>
internal static class EmailDesign
{
    public const string Background = "#f5f5f6";
    public const string Surface = "#ffffff";
    public const string Surface2 = "#f4f4f5";
    public const string Foreground = "#0a0a0b";
    public const string Body = "#27272a";
    public const string Muted = "#5b5b66";
    public const string Border = "#e4e4e7";
    public const string Primary = "#c8161e";
    public const string Brand = "#e02028";
    public const string PrimarySoft = "#fdecec";
    public const string Amber = "#b45309";
    public const string Font = "'Inter','Segoe UI',Roboto,Helvetica,Arial,sans-serif";
    public const string Mono = "'JetBrains Mono',Consolas,'Courier New',monospace";

    public static string E(string value) => WebUtility.HtmlEncode(value);

    /// <summary>Full HTML document: wordmark header with a badge, the body rows, and the standard footer.</summary>
    public static string Shell(string subject, string preheader, string badge, string bodyRows, string recipientEmail, string year) => $$"""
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
        <div style="display:none;max-height:0;overflow:hidden;opacity:0;color:transparent;">{{E(preheader)}}</div>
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
              <span style="display:inline-block;padding:5px 10px;border-radius:999px;background:{{PrimarySoft}};color:{{Primary}};font-size:11px;font-weight:600;letter-spacing:.02em;">{{E(badge)}}</span>
            </td>
          </tr></table>
        </td></tr>

        {{bodyRows}}

        <tr><td style="padding:18px 32px;background:{{Surface2}};border-top:1px solid {{Border}};font-size:11px;line-height:1.6;color:{{Muted}};">
          Sent to {{E(recipientEmail)}} for your SolvoSky Defender account.
          This is an automated message &ndash; replies are not monitored.<br>
          &copy; {{year}} SolvoSky &middot; External Attack Surface Management
        </td></tr>
        </table>

        </td></tr>
        </table>
        </body>
        </html>
        """;

    /// <summary>Heading, greeting and intro paragraph.</summary>
    public static string Intro(string heading, string recipientName, string intro) => $$"""
        <tr><td style="padding:32px 32px 8px;">
          <h1 style="margin:0 0 14px;font-size:22px;line-height:1.3;font-weight:700;color:{{Foreground}};">{{E(heading)}}</h1>
          <p style="margin:0 0 12px;font-size:15px;line-height:1.6;">Hello {{E(recipientName)}},</p>
          <p style="margin:0;font-size:15px;line-height:1.6;color:{{Body}};">{{E(intro)}}</p>
        </td></tr>
        """;

    /// <summary>The single call-to-action button plus the URL as text (the e-mail's only link).</summary>
    public static string Button(string url, string label) => $$"""
        <tr><td align="center" style="padding:28px 32px 6px;">
          <table role="presentation" cellpadding="0" cellspacing="0"><tr>
            <td style="border-radius:10px;background:{{Primary}};">
              <a href="{{E(url)}}" style="display:inline-block;padding:14px 30px;font-size:15px;font-weight:600;color:#ffffff;text-decoration:none;border-radius:10px;">{{E(label)}}</a>
            </td>
          </tr></table>
          <p style="margin:12px 0 0;font-size:12px;color:{{Muted}};word-break:break-all;">Or open {{E(url)}}</p>
        </td></tr>
        """;

    /// <summary>Numbered "what happens next" list. Steps are plain text (encoded here).</summary>
    public static string Steps(string title, IEnumerable<(string Title, string Text)> steps, string? footnote)
    {
        var rows = string.Concat(steps.Select((s, i) => $$"""
            <tr>
              <td style="width:30px;vertical-align:top;padding:0 0 12px;">
                <div style="width:22px;height:22px;border-radius:999px;background:{{PrimarySoft}};color:{{Primary}};font-size:12px;font-weight:700;line-height:22px;text-align:center;">{{i + 1}}</div>
              </td>
              <td style="vertical-align:top;padding:1px 0 12px;font-size:13px;line-height:1.5;color:{{Body}};">
                <strong style="color:{{Foreground}};">{{E(s.Title)}}</strong> &ndash; {{E(s.Text)}}
              </td>
            </tr>
            """));
        var note = footnote is null ? string.Empty : $"<p style=\"margin:8px 0 0;font-size:13px;line-height:1.6;color:{Body};\">{E(footnote)}</p>";
        return $$"""
            <tr><td style="padding:24px 32px 0;">
              <div style="font-size:13px;font-weight:700;margin-bottom:12px;">{{E(title)}}</div>
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0">{{rows}}</table>
              {{note}}
            </td></tr>
            """;
    }

    /// <summary>Amber security notice. <paramref name="html"/> must already be encoded.</summary>
    public static string Notice(string html) => $$"""
        <tr><td style="padding:24px 32px 32px;">
          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#fff8eb;border-left:3px solid {{Amber}};border-radius:6px;">
            <tr><td style="padding:12px 16px;font-size:12px;line-height:1.6;color:#3f3f46;">
              <strong style="color:{{Amber}};">Security notice.</strong> {{html}}
            </td></tr>
          </table>
        </td></tr>
        """;

    /// <summary>"contact your administrator[ or support@…]" – encoded.</summary>
    public static string Contact(string? supportEmail) =>
        string.IsNullOrWhiteSpace(supportEmail)
            ? "contact your administrator"
            : $"contact your administrator or <span style=\"color:{Foreground};font-weight:600;\">{E(supportEmail.Trim())}</span>";

    public static void RequireWebUrl(Uri url, string parameterName)
    {
        if (!url.IsAbsoluteUri || url.Scheme is not ("https" or "http"))
        {
            throw new ArgumentException("The link must be an absolute http(s) URL.", parameterName);
        }
    }
}
