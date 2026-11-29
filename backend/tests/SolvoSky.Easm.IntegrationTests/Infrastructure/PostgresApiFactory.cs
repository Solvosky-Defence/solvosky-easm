using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Infrastructure.Persistence;

using Testcontainers.PostgreSql;

namespace SolvoSky.Easm.IntegrationTests.Infrastructure;

/// <summary>
/// API + a real, throw-away PostgreSQL 18 container (Testcontainers). Docker must be running.
/// Applies all EF Core migrations once per test class, exactly like a fresh environment.
/// </summary>
public sealed class PostgresApiFactory : ApiFactory, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:18")
        .WithDatabase("easm_test")
        .WithUsername("easm_test")
        .WithPassword(Guid.NewGuid().ToString("N"))
        .Build();

    protected override IReadOnlyDictionary<string, string> Settings => new Dictionary<string, string>
    {
        ["ConnectionStrings:Postgres"] = _postgres.GetConnectionString(),
        ["Cors:AllowedOrigins:0"] = AllowedOrigin,
    };

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<EasmDbContext>();
        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _postgres.DisposeAsync();
    }

    /// <summary>Runs <paramref name="action"/> with a fresh DbContext from the API's service provider.</summary>
    public async Task<T> WithDbAsync<T>(Func<EasmDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<EasmDbContext>());
    }
}