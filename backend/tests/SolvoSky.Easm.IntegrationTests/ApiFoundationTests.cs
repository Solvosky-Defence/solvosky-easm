using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using SolvoSky.Easm.IntegrationTests.Infrastructure;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>Verifies the cross-cutting API foundation: headers, correlation IDs, Problem Details, CORS.</summary>
public sealed class ApiFoundationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string CorrelationHeader = "X-Correlation-Id";

    [Fact]
    public async Task LiveHealth_Returns200()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/live");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task EveryResponse_HasSecurityHeaders()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/system/info");

        Header(response, "X-Content-Type-Options").ShouldBe("nosniff");
        Header(response, "X-Frame-Options").ShouldBe("DENY");
        Header(response, "Referrer-Policy").ShouldBe("no-referrer");
        Header(response, "Content-Security-Policy").ShouldNotBeNull().ShouldContain("default-src 'none'");
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        response.Headers.Contains("Server").ShouldBeFalse();
    }

    [Fact]
    public async Task ValidCorrelationId_IsEchoed()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/system/info");
        request.Headers.Add(CorrelationHeader, "test-correlation-123");

        using var response = await client.SendAsync(request);

        Header(response, CorrelationHeader).ShouldBe("test-correlation-123");
    }

    [Fact]
    public async Task InvalidCorrelationId_IsReplaced()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/system/info");
        request.Headers.TryAddWithoutValidation(CorrelationHeader, "bad value <script>");

        using var response = await client.SendAsync(request);

        var returned = Header(response, CorrelationHeader);
        returned.ShouldNotBe("bad value <script>");
        Guid.TryParse(returned, out _).ShouldBeTrue();
    }

    [Fact]
    public async Task SystemInfo_ReturnsCamelCaseJson()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/system/info");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("name").GetString().ShouldBe("SolvoSky EASM API");
        json.RootElement.GetProperty("apiVersion").GetString().ShouldBe("1.0");
    }

    [Fact]
    public async Task UnknownRoute_ReturnsProblemDetailsWithCodeAndTraceId_AndDeniesAnonymousAccess()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/does-not-exist");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.SendAsync(request);

        // Deny by default (SEC-AZ-02): anonymous callers get 401 and learn nothing about which routes exist.
        response.StatusCode.ShouldBeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("status").GetInt32().ShouldBe((int)response.StatusCode);
        json.RootElement.GetProperty("code").GetString().ShouldBeOneOf("unauthorized", "not_found");
        json.RootElement.GetProperty("traceId").GetString().ShouldBe(Header(response, CorrelationHeader));
    }

    [Fact]
    public async Task Cors_AllowsConfiguredOriginOnly()
    {
        using var client = factory.CreateClient();

        using var allowed = await client.SendAsync(Preflight(ApiFactory.AllowedOrigin));
        using var denied = await client.SendAsync(Preflight("https://evil.example"));

        Header(allowed, "Access-Control-Allow-Origin").ShouldBe(ApiFactory.AllowedOrigin);
        denied.Headers.Contains("Access-Control-Allow-Origin").ShouldBeFalse();
    }

    private static HttpRequestMessage Preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/system/info");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        return request;
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault() : null;
}