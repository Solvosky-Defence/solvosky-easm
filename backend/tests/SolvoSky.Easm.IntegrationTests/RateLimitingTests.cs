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

    [Fact]
    public async Task ExceedingHealthReadyLimit_Returns429WithRetryAfter_WhileLiveStaysAvailable()
    {
        const int healthLimit = 2;
        await using var healthFactory = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("RateLimiting:Global:PermitLimit", "100");
            b.UseSetting("RateLimiting:Health:PermitLimit", healthLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));
            b.UseSetting("RateLimiting:Health:WindowSeconds", "60");
        });
        using var client = healthFactory.CreateClient();

        for (var i = 0; i < healthLimit; i++)
        {
            using var ok = await client.GetAsync("/health/ready");
            ok.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }

        using var limited = await client.GetAsync("/health/ready");
        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limited.Headers.RetryAfter.ShouldNotBeNull();

        using var json = JsonDocument.Parse(await limited.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("code").GetString().ShouldBe("rate_limited");
        json.RootElement.GetProperty("traceId").GetString().ShouldNotBeNullOrEmpty();

        using var live = await client.GetAsync("/health/live");
        live.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}