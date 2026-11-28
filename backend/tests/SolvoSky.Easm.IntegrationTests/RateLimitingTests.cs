using System.Net;
using System.Text.Json;
using SolvoSky.Easm.IntegrationTests.Infrastructure;

namespace SolvoSky.Easm.IntegrationTests;

public sealed class RateLimitingTests(StrictRateLimitApiFactory factory) : IClassFixture<StrictRateLimitApiFactory>
{
    [Fact]
    public async Task ExceedingGlobalLimit_Returns429ProblemWithRetryAfter_AndHealthStaysAvailable()
    {
        using var client = factory.CreateClient();

        for (var i = 0; i < StrictRateLimitApiFactory.GlobalPermitLimit; i++)
        {
            using var ok = await client.GetAsync("/api/v1/system/info");
            ok.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var limited = await client.GetAsync("/api/v1/system/info");

        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limited.Headers.RetryAfter.ShouldNotBeNull();

        using var json = JsonDocument.Parse(await limited.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("code").GetString().ShouldBe("rate_limited");
        json.RootElement.GetProperty("traceId").GetString().ShouldNotBeNullOrEmpty();

        using var health = await client.GetAsync("/health/live");
        health.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
