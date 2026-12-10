using System.Net;
using System.Text;

using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Infrastructure.Notifications;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Settings;

namespace SolvoSky.Easm.UnitTests.Admin;

/// <summary>Key status and connection tests of Platform settings → Providers &amp; e-mail (no network).</summary>
public sealed class IntegrationsTests
{
    // Made-up value for the tests only.
    private const string FakeKey = "test-only-not-a-secret";

    private static (Integrations Integrations, FakeHandler Handler) Create(HttpStatusCode status, string body = "{}")
    {
        var handler = new FakeHandler(status, body);
        var scanning = new ScanningOptions { AbuseIpDbKey = FakeKey, AbuseChAuthKey = FakeKey, SpamhausDqsKey = "testonlykey0000" };
        var email = new EmailOptions { BrevoApi = new BrevoApiOptions { ApiKey = FakeKey } };
        return (new Integrations(new Factory(handler), Options.Create(scanning), Options.Create(email)), handler);
    }

    [Fact]
    public void Providers_ShowOnlyWhetherAKeyIsSet()
    {
        var (integrations, _) = Create(HttpStatusCode.OK);
        integrations.Providers.ShouldAllBe(p => p.Configured);
        string.Join(' ', integrations.Providers.Select(p => p.ToString())).ShouldNotContain(FakeKey);

        var empty = new Integrations(new Factory(new FakeHandler(HttpStatusCode.OK, "{}")), Options.Create(new ScanningOptions()), Options.Create(new EmailOptions()));
        empty.Providers.ShouldAllBe(p => !p.Configured);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    [InlineData(HttpStatusCode.TooManyRequests, false)]
    [InlineData(HttpStatusCode.BadGateway, false)]
    public async Task AbuseIpDbAndBrevo_ReportTheAnswer_WithoutTheKey(HttpStatusCode status, bool ok)
    {
        foreach (var provider in new[] { Integrations.AbuseIpDb, Integrations.Brevo })
        {
            var (integrations, handler) = Create(status);

            var result = await integrations.TestAsync(provider, CancellationToken.None);

            result.Ok.ShouldBe(ok);
            result.Message.ShouldNotContain(FakeKey);
            handler.Url.ShouldNotBeNull().ShouldNotContain(FakeKey);
        }
    }

    [Theory]
    [InlineData("""{"query_status":"no_results"}""", true)]
    [InlineData("""{"query_status":"ok"}""", true)]
    [InlineData("""{"query_status":"unknown_auth_key"}""", false)]
    public async Task AbuseCh_NeedsAUsableAnswer(string body, bool ok)
    {
        var (integrations, _) = Create(HttpStatusCode.OK, body);

        (await integrations.TestAsync(Integrations.AbuseCh, CancellationToken.None)).Ok.ShouldBe(ok);
    }

    [Theory]
    [InlineData("""{"Status":0,"Answer":[{"name":"x.example.com","type":1,"TTL":60,"data":"127.0.0.2"}]}""", true)]
    [InlineData("""{"Status":3}""", false)]
    public async Task Spamhaus_MustListItsOwnTestEntry(string body, bool ok)
    {
        var (integrations, _) = Create(HttpStatusCode.OK, body);

        (await integrations.TestAsync(Integrations.Spamhaus, CancellationToken.None)).Ok.ShouldBe(ok);
    }

    [Fact]
    public void TestEmail_EncodesTheName_AndHasNoLink()
    {
        var email = TestEmail.Render("<b>Ana</b>", "ana@example.com", new DateTimeOffset(2026, 12, 10, 6, 0, 0, TimeSpan.Zero), "[QA]");

        email.Subject.ShouldBe("[QA] SolvoSky Defender test e-mail");
        email.Html.ShouldNotContain("<b>Ana</b>");
        email.Html.ShouldContain("10 Dec 2026, 11:30 AM IST");
        email.Text.ShouldNotContain("http");
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class FakeHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string? Url { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Url = request.RequestUri?.AbsoluteUri;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}