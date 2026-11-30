using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SolvoSky.Easm.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real API pipeline in memory. Uses environment "Testing" and test-only settings
/// (no secrets; the Postgres connection points at a closed port – readiness is not tested here).
/// Database-backed tests with Testcontainers are added together with the database (task A14/A19).
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string AllowedOrigin = "https://app.solvosky.test";

    /// <summary>Test-only signing key (not a secret; production keys come from the secret store).</summary>
    public const string TestSigningKey = "dGVzdC1vbmx5LXNpZ25pbmcta2V5LWZvci1pbnRlZ3JhdGlvbi10ZXN0cyE=";

    /// <summary>Cloudflare's public "always passes" Turnstile test secret.</summary>
    public const string TestTurnstileSecret = "1x0000000000000000000000000000000AA";

    protected virtual IReadOnlyDictionary<string, string> Settings { get; } = new Dictionary<string, string>
    {
        ["ConnectionStrings:Postgres"] = "Host=127.0.0.1;Port=1;Database=easm_test;Username=test;Password=test",
        ["Cors:AllowedOrigins:0"] = AllowedOrigin,
        ["Auth:SigningKey"] = TestSigningKey,
        ["Turnstile:SecretKey"] = TestTurnstileSecret,
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }
    }
}

/// <summary>API with a very small global rate limit, to test 429 behaviour.</summary>
public sealed class StrictRateLimitApiFactory : ApiFactory
{
    public const int GlobalPermitLimit = 3;

    protected override IReadOnlyDictionary<string, string> Settings { get; } = new Dictionary<string, string>
    {
        ["ConnectionStrings:Postgres"] = "Host=127.0.0.1;Port=1;Database=easm_test;Username=test;Password=test",
        ["RateLimiting:Global:PermitLimit"] = GlobalPermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["RateLimiting:Global:WindowSeconds"] = "60",
        ["Auth:SigningKey"] = TestSigningKey,
        ["Turnstile:SecretKey"] = TestTurnstileSecret,
    };
}