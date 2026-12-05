using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Notifications;

namespace SolvoSky.Easm.Infrastructure.Notifications;

/// <summary>
/// Sends one e-mail through Brevo's transactional e-mail API (POST https://api.brevo.com/v3/smtp/email) over
/// HTTPS – for hosts that block outbound SMTP ports (Render's free plan). Fixed, trusted host; certificates are
/// validated by .NET; the API key goes in the request header only and is never logged. Like the SMTP sender, logs
/// hold the outcome and Brevo's short reason – never the address list, subject, body or key.
/// </summary>
internal sealed partial class BrevoApiEmailSender(HttpClient http, IOptions<EmailOptions> options, ILogger<BrevoApiEmailSender> logger) : IEmailSender
{
    public static readonly Uri BaseAddress = new("https://api.brevo.com/");

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task SendAsync(OutgoingEmail email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);
        var settings = options.Value;

        var body = new BrevoEmail(
            new BrevoContact(settings.FromAddress, Clean(settings.FromName)),
            [new BrevoContact(email.ToAddress, Clean(email.ToName))],
            Clean(email.Subject),
            email.Html,
            email.Text);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(settings.BrevoApi.TimeoutSeconds, 5, 120)));

        using var request = new HttpRequestMessage(HttpMethod.Post, "v3/smtp/email")
        {
            Content = JsonContent.Create(body, options: Json),
        };
        request.Headers.Add("api-key", settings.BrevoApi.ApiKey);
        request.Headers.Accept.ParseAdd("application/json");

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, timeout.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw; // shutdown: let it bubble
        }
        catch (Exception exception) when (exception is OperationCanceledException or HttpRequestException)
        {
            var code = exception is OperationCanceledException ? "brevo_timeout" : "brevo_unreachable";
            LogFailed(logger, code, exception.GetType().Name);
            throw new EmailDeliveryException(code, exception);
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            var code = response.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "brevo_auth_failed",
                HttpStatusCode.TooManyRequests => "brevo_rate_limited",
                _ => $"brevo_{(int)response.StatusCode}",
            };
            LogFailed(logger, code, await ReasonAsync(response, cancellationToken));
            throw new EmailDeliveryException(code, null);
        }
    }

    /// <summary>Brevo's own short error text (e.g. "Key not found", "sender not valid"), cleaned and cut.</summary>
    private static async Task<string> ReasonAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var status = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var root = document.RootElement;
            var text = root.ValueKind == JsonValueKind.Object
                ? $"{Text(root, "code")} {Text(root, "message")}".Trim()
                : string.Empty;
            text = new string(text.Where(c => !char.IsControl(c)).ToArray());
            if (text.Length == 0)
            {
                return status;
            }

            return text.Length <= 300 ? text : text[..300];
        }
        catch (Exception exception) when (exception is JsonException or HttpRequestException or OperationCanceledException)
        {
            return status;
        }
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;

    // Display names come from user data: no line breaks or control characters.
    private static string Clean(string value) => new(value.Where(c => !char.IsControl(c)).ToArray());

    [LoggerMessage(Level = LogLevel.Warning, Message = "Brevo API delivery failed: {Code} – Brevo said: {Reason}")]
    private static partial void LogFailed(ILogger logger, string code, string reason);

    private sealed record BrevoContact(string Email, string? Name);

    private sealed record BrevoEmail(BrevoContact Sender, IReadOnlyList<BrevoContact> To, string Subject, string HtmlContent, string TextContent);
}