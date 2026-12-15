using System.Net;
using System.Net.Http.Json;

using SolvoSky.Easm.Api.Configuration;
using SolvoSky.Easm.IntegrationTests.Infrastructure;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>
/// Real visitor IP behind the frontend proxy (Vercel) and session-upkeep rate-limit isolation
/// (security audit 2026-12-14, X-cd5a5a3e99).
/// </summary>
public sealed class FrontendProxyTests
{
    [Theory]
    [InlineData("", true)]
    [InlineData("too-short-secret", false)]
    [InlineData("0123456789abcdef0123456789abcdef", true)]
    public void Settings_RequiresEmptyOrAtLeast32CharacterSecret(string secret, bool valid)
    {
        FrontendProxySettings.IsValid(new FrontendProxySettings { SharedSecret = secret }).ShouldBe(valid);
    }

    [Theory]
    [InlineData("X-Origin-Secret", true)]
    [InlineData("X-Real-IP", true)]
    [InlineData("", false)]
    [InlineData("Bad Header", false)]
    public void Settings_ValidatesHeaderNames(string headerName, bool valid)
    {
        FrontendProxySettings.IsValid(new FrontendProxySettings { SecretHeader = headerName }).ShouldBe(valid);
        FrontendProxySettings.IsValid(new FrontendProxySettings { ClientIpHeader = headerName }).ShouldBe(valid);
    }

    [Fact]
    public async Task TrustedProxySecret_IsolatesAuthLimitsPerVisitorIp_AndUntrustedHeadersAreIgnored()
    {
        const string sharedSecret = "0123456789abcdef0123456789abcdef";
        await using var factory = new ProxyApiFactory(sharedSecret, authPermitLimit: 2);
        using var client = factory.CreateClient();

        // Exhaust the auth limit for visitor A via the trusted proxy headers.
        for (var i = 0; i < 2; i++)
        {
            using var attempt = await SendLoginAsync(client, sharedSecret, "203.0.113.10");
            attempt.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }

        using var blockedA = await SendLoginAsync(client, sharedSecret, "203.0.113.10");
        blockedA.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);

        // Visitor B behind the same proxy still has their own auth allowance.
        using var allowedB = await SendLoginAsync(client, sharedSecret, "203.0.113.11");
        allowedB.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);

        // Spoofed/wrong proxy secret cannot use X-Real-IP to bypass the direct-connection limit.
        for (var i = 0; i < 2; i++)
        {
            using var unverified = await SendLoginAsync(client, "wrong-secret-0123456789abcdef0123", $"198.51.100.{i + 1}");
            unverified.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }

        using var blockedDirect = await SendLoginAsync(client, null, "198.51.100.99");
        blockedDirect.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task ExhaustingAuthLimit_DoesNotBlockSessionUpkeepEndpoints()
    {
        const string sharedSecret = "0123456789abcdef0123456789abcdef";
        const string visitorIp = "203.0.113.50";
        await using var factory = new ProxyApiFactory(sharedSecret, authPermitLimit: 2);
        using var client = factory.CreateClient();

        for (var i = 0; i < 2; i++)
        {
            using var attempt = await SendLoginAsync(client, sharedSecret, visitorIp);
            attempt.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }

        using var blockedLogin = await SendLoginAsync(client, sharedSecret, visitorIp);
        blockedLogin.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);

        // Refresh, logout and session use the normal "api" limit ([SessionRateLimit]), never the strict "auth" bucket.
        using var refresh = await SendWithProxyHeadersAsync(client, HttpMethod.Post, "/api/v1/auth/refresh", sharedSecret, visitorIp);
        refresh.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);

        using var logout = await SendWithProxyHeadersAsync(client, HttpMethod.Post, "/api/v1/auth/logout", sharedSecret, visitorIp);
        logout.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);

        using var session = await SendWithProxyHeadersAsync(client, HttpMethod.Get, "/api/v1/auth/session", sharedSecret, visitorIp);
        session.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static Task<HttpResponseMessage> SendLoginAsync(HttpClient client, string? secret, string realIp) =>
        SendWithProxyHeadersAsync(
            client,
            HttpMethod.Post,
            "/api/v1/auth/login",
            secret,
            realIp,
            JsonContent.Create(new { email = "nobody@example.com", password = "not-valid-password", captchaToken = "tok" }));

    private static Task<HttpResponseMessage> SendWithProxyHeadersAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string? secret,
        string realIp,
        HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };
        if (secret is not null)
        {
            request.Headers.Add("X-Origin-Secret", secret);
        }

        request.Headers.Add("X-Real-IP", realIp);
        return client.SendAsync(request);
    }

    private sealed class ProxyApiFactory(string sharedSecret, int authPermitLimit) : ApiFactory
    {
        protected override IReadOnlyDictionary<string, string> Settings { get; } = new Dictionary<string, string>
        {
            ["ConnectionStrings:Postgres"] = "Host=127.0.0.1;Port=1;Database=easm_test;Username=test;Password=test",
            ["Cors:AllowedOrigins:0"] = AllowedOrigin,
            ["Auth:SigningKey"] = TestSigningKey,
            ["Turnstile:SecretKey"] = TestTurnstileSecret,
            ["FrontendProxy:SharedSecret"] = sharedSecret,
            ["RateLimiting:Auth:PermitLimit"] = authPermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["RateLimiting:Auth:WindowSeconds"] = "60",
            ["RateLimiting:Global:PermitLimit"] = "100",
            ["RateLimiting:Global:WindowSeconds"] = "60",
        };
    }
}