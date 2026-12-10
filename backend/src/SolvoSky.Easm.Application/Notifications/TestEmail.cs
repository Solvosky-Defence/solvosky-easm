using System.Globalization;

namespace SolvoSky.Easm.Application.Notifications;

/// <summary>"Send test e-mail" in Platform settings: shows that delivery works. No link and no secret.</summary>
public static class TestEmail
{
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    public const string Subject = "SolvoSky Defender test e-mail";

    public static OutgoingEmail Render(string recipientName, string recipientEmail, DateTimeOffset now, string? subjectTag)
    {
        var tag = string.IsNullOrWhiteSpace(subjectTag) ? string.Empty : $"{subjectTag.Trim()} ";
        var subject = tag + Subject;
        var sentAt = now.ToOffset(Ist).ToString("d MMM yyyy, h:mm tt 'IST'", CultureInfo.InvariantCulture);
        var intro = $"E-mail delivery works. You asked for this test in Platform settings on {sentAt}. There is nothing you need to do.";
        var html = EmailDesign.Shell(
            subject,
            "E-mail delivery works.",
            "Test",
            EmailDesign.Intro("Test e-mail", recipientName, intro),
            recipientEmail,
            now.ToOffset(Ist).Year.ToString(CultureInfo.InvariantCulture));
        var text = $"SOLVOSKY DEFENDER\nTest e-mail\n\nHello {recipientName},\n\n{intro}\n\nSolvoSky Defender - External Attack Surface Management. This is an automated message.\n";
        return new OutgoingEmail(recipientEmail, recipientName, subject, html, text);
    }
}