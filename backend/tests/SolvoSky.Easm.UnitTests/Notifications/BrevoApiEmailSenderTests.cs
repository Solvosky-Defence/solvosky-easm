using System.Net;
using System.Text;
using System.Text.Json;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Infrastructure.Notifications;

namespace SolvoSky.Easm.UnitTests.Notifications;

/// <summary>E-mail through Brevo's HTTPS API (hosts that block SMTP ports).</summary>
public sealed class BrevoApiEmailSenderTests
{
    private static readonly OutgoingEmail Email = new("asha@example.com", "Asha\r\nBcc: x", "Welcome", "<p>Hi</p>", "Hi");

    private static EmailOptions Settings() => new()
    {
        Enabled = true,
        Transport = EmailTransport.BrevoApi,
        FromAddress = "no-reply@solvosky.in",
        FromName = "SolvoSky Defender",
        BrevoApi = { ApiKey = "xkeysib-test-only" },
    };

    private static (BrevoApiEmailSender Sender, FakeHandler Handler) Create(HttpStatusCode status, string body = "{}")
    {
        var handler = new FakeHandler(status, body);
        var http = new HttpClient(handler) { BaseAddress = BrevoApiEmailSender.BaseAddress };
        return (new BrevoApiEmailSender(http, Options.Create(Settings()), NullLogger<BrevoApiEmailSender>.Instance), handler);
    }

    [Fact]
    public async Task Sends_one_message_to_the_brevo_api_with_the_key_in_the_header()
    {
        var (sender, handler) = Create(HttpStatusCode.Created, """{"messageId":"<1@smtp-relay.mailin.fr>"}""");

        await sender.SendAsync(Email, CancellationToken.None);

        handler.Request!.Method.ShouldBe(HttpMethod.Post);
        handler.Request.RequestUri!.ToString().ShouldBe("https://api.brevo.com/v3/smtp/email");
        handler.Request.Headers.GetValues("api-key").ShouldBe(["xkeysib-test-only"]);
        using var json = JsonDocument.Parse(handler.Body!);
        var root = json.RootElement;
        root.GetProperty("sender").GetProperty("email").GetString().ShouldBe("no-reply@solvosky.in");
        root.GetProperty("to")[0].GetProperty("email").GetString().ShouldBe("asha@example.com");
        root.GetProperty("to")[0].GetProperty("name").GetString().ShouldBe("AshaBcc: x"); // no header injection
        root.GetProperty("subject").GetString().ShouldBe("Welcome");
        root.GetProperty("htmlContent").GetString().ShouldBe("<p>Hi</p>");
        root.GetProperty("textContent").GetString().ShouldBe("Hi");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "brevo_auth_failed")]
    [InlineData(HttpStatusCode.TooManyRequests, "brevo_rate_limited")]
    [InlineData(HttpStatusCode.BadRequest, "brevo_400")]
    public async Task A_rejected_message_fails_with_a_short_code(HttpStatusCode status, string code)
    {
        var (sender, _) = Create(status, """{"code":"unauthorized","message":"Key not found"}""");

        var error = await Should.ThrowAsync<EmailDeliveryException>(() => sender.SendAsync(Email, CancellationToken.None));

        error.Code.ShouldBe(code);
    }

    [Fact]
    public void Settings_require_an_api_key_for_the_brevo_transport()
    {
        EmailOptions.Validate(Settings(), isDevelopment: false).ShouldBeNull();

        var noKey = Settings();
        noKey.BrevoApi.ApiKey = null;
        EmailOptions.Validate(noKey, isDevelopment: false).ShouldNotBeNull();

        var badKey = Settings();
        badKey.BrevoApi.ApiKey = "key\r\nX-Other: 1";
        EmailOptions.Validate(badKey, isDevelopment: false).ShouldNotBeNull();
    }

    private sealed class FakeHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}