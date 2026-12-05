using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Application.Identity;

namespace SolvoSky.Easm.IntegrationTests.Infrastructure;

/// <summary>
/// Creates organisations and signed-in users through the real API (Super Admin → organisation → invited user →
/// activation). The authenticator step is switched off for these helpers; AuthFlowTests cover it.
/// Passwords here are test-only values.
/// </summary>
internal static class TestAccounts
{
    public const string Password = "violet-harbour-lamp-93!";

    public static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5.5));

    public static WebApplicationFactory<Program> NoMfa(PostgresApiFactory factory) =>
        factory.WithWebHostBuilder(b => b.UseSetting("Auth:RequireMfa", "false"));

    public static HttpClient Client(WebApplicationFactory<Program> app, string? token = null)
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
            AllowAutoRedirect = false,
        });
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    public static async Task<string> ActivateAsync(HttpClient client, string loginPath, string email, string temporaryPassword)
    {
        using var login = await client.PostAsJsonAsync(loginPath, new { email, password = temporaryPassword, captchaToken = FakeTurnstileVerifier.ValidToken });
        login.StatusCode.ShouldBe(HttpStatusCode.OK, await login.Content.ReadAsStringAsync());
        var step = await JsonAsync(login);

        using var password = await client.PostAsJsonAsync("/api/v1/auth/activation/password", new { stepToken = step.GetProperty("stepToken").GetString(), newPassword = Password });
        password.StatusCode.ShouldBe(HttpStatusCode.OK, await password.Content.ReadAsStringAsync());
        return (await JsonAsync(password)).GetProperty("session").GetProperty("accessToken").GetString()!;
    }

    public static async Task<string> SuperAdminTokenAsync(PostgresApiFactory factory, WebApplicationFactory<Program> app)
    {
        var email = $"admin-{Guid.NewGuid():N}@example.com";
        await using var scope = factory.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<CreateSuperAdminHandler>()
            .HandleAsync(new CreateSuperAdminCommand(email, "Platform Admin", AllowAdditional: true), CancellationToken.None);

        using var client = Client(app);
        return await ActivateAsync(client, "/api/v1/auth/admin/login", email, result.TemporaryPassword);
    }

    /// <summary>Creates an organisation with a first Org Admin and returns its ID, root domain and the admin's token.</summary>
    public static async Task<TestOrganization> CreateOrganizationAsync(
        WebApplicationFactory<Program> app,
        HttpClient superAdmin,
        string[] modules)
    {
        var name = $"Tenant {Guid.NewGuid():N}";
        var domain = $"{Guid.NewGuid():N}.example.com";
        var email = $"orgadmin-{Guid.NewGuid():N}@example.com";
        using var response = await superAdmin.PostAsJsonAsync("/api/v1/admin/organizations", new
        {
            name,
            plan = "Professional",
            term = "OneYear",
            startsOn = Today,
            amount = 1000m,
            modules,
            identifiers = new[]
            {
                new { type = "domain", value = domain },
                new { type = "keyword", value = $"Brand {Guid.NewGuid():N}"[..20] },
            },
            firstAdmin = new { name = "Org Admin", email },
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var body = await JsonAsync(response);
        var temporaryPassword = body.GetProperty("firstAdmin").GetProperty("temporaryPassword").GetString()!;

        using var client = Client(app);
        var token = await ActivateAsync(client, "/api/v1/auth/login", email, temporaryPassword);
        return new TestOrganization(body.GetProperty("id").GetGuid(), name, domain, email, token);
    }

    /// <summary>Invites an Analyst into an organisation (as Super Admin) and returns their token.</summary>
    public static async Task<string> AnalystTokenAsync(WebApplicationFactory<Program> app, HttpClient superAdmin, Guid organizationId)
    {
        var email = $"analyst-{Guid.NewGuid():N}@example.com";
        using var response = await superAdmin.PostAsJsonAsync("/api/v1/admin/users", new { organizationId, name = "Analyst", email, role = "Analyst" });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var temporaryPassword = (await JsonAsync(response)).GetProperty("temporaryPassword").GetString()!;

        using var client = Client(app);
        return await ActivateAsync(client, "/api/v1/auth/login", email, temporaryPassword);
    }
}

internal sealed record TestOrganization(Guid Id, string Name, string Domain, string AdminEmail, string AdminToken);