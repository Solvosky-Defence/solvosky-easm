using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.IntegrationTests.Infrastructure;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>
/// Super Admin Panel API against real PostgreSQL: access control, onboarding, allowances, identifiers,
/// subscriptions, scanning rules, soft delete, takedowns and the append-only audit log.
/// The authenticator step is switched off for these tests (covered by AuthFlowTests).
/// </summary>
public sealed class AdminApiTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Password = "violet-harbour-lamp-93!";

    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5.5));

    private WebApplicationFactory<Program> NoMfa() => factory.WithWebHostBuilder(b => b.UseSetting("Auth:RequireMfa", "false"));

    private static HttpClient Client(WebApplicationFactory<Program> app, string? token = null)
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

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    /// <summary>Activates an account with its temporary password and returns an access token (MFA off).</summary>
    private static async Task<string> ActivateAsync(HttpClient client, string loginPath, string email, string temporaryPassword)
    {
        using var login = await client.PostAsJsonAsync(loginPath, new { email, password = temporaryPassword, captchaToken = FakeTurnstileVerifier.ValidToken });
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var step = await JsonAsync(login);

        using var password = await client.PostAsJsonAsync("/api/v1/auth/activation/password", new { stepToken = step.GetProperty("stepToken").GetString(), newPassword = Password });
        password.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await JsonAsync(password)).GetProperty("session").GetProperty("accessToken").GetString()!;
    }

    private async Task<string> SuperAdminTokenAsync(WebApplicationFactory<Program> app)
    {
        var email = $"admin-{Guid.NewGuid():N}@example.com";
        await using var scope = factory.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<CreateSuperAdminHandler>()
            .HandleAsync(new CreateSuperAdminCommand(email, "Platform Admin", AllowAdditional: true), CancellationToken.None);

        using var client = Client(app);
        return await ActivateAsync(client, "/api/v1/auth/admin/login", email, result.TemporaryPassword);
    }

    private static object NewOrganization(string name, object? firstAdmin = null, object? allowances = null) => new
    {
        name,
        plan = "Professional",
        allowances,
        term = "OneYear",
        startsOn = Today,
        endsOn = (DateOnly?)null,
        amount = 450000.50m,
        modules = new[] { "assetscope", "surfacewatch" },
        identifiers = new[]
        {
            new { type = "domain", value = $"{Guid.NewGuid():N}.example.com" },
            new { type = "keyword", value = "Acme Pay" },
        },
        firstAdmin,
    };

    private static async Task<(Guid Id, JsonElement Body)> CreateOrganizationAsync(HttpClient admin, object request)
    {
        using var response = await admin.PostAsJsonAsync("/api/v1/admin/organizations", request);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var body = await JsonAsync(response);
        return (body.GetProperty("id").GetGuid(), body);
    }

    [Fact]
    public async Task History_ShowsWhatChangedAndWho_ExportsCsvAndPdf_AndSummarisesScans()
    {
        await using var app = NoMfa();
        using var admin = Client(app, await SuperAdminTokenAsync(app));
        var (id, _) = await CreateOrganizationAsync(admin, NewOrganization($"History Co {Guid.NewGuid():N}"));
        (await admin.PostAsync($"/api/v1/admin/organizations/{id}/subscription/pause", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // What changed, in plain words, and who changed it.
        var history = await JsonAsync(await admin.GetAsync($"/api/v1/admin/organizations/{id}/subscription-history"));
        history[0].GetProperty("action").GetString().ShouldBe("Paused");
        history[0].GetProperty("changes")[0].GetString().ShouldBe("Status Active → Paused");
        history[0].GetProperty("changedBy").GetString().ShouldNotBeNullOrWhiteSpace();
        history[1].GetProperty("changes")[0].GetString()!.ShouldStartWith("Subscription created: Professional, 1 year");

        // Date filters (India days) and "subscription on a date".
        var tomorrow = Uri.EscapeDataString($"{Today.AddDays(1):yyyy-MM-dd}T00:00:00+05:30");
        (await JsonAsync(await admin.GetAsync($"/api/v1/admin/organizations/{id}/subscription-history?from={tomorrow}"))).GetArrayLength().ShouldBe(0);
        var today = Uri.EscapeDataString($"{Today:yyyy-MM-dd}T00:00:00+05:30");
        var activityToday = await JsonAsync(await admin.GetAsync($"/api/v1/admin/activity?organizationId={id}&from={today}"));
        activityToday.GetProperty("totalCount").GetInt32().ShouldBeGreaterThan(0); // India-time dates work (sent as +05:30)
        var scansLater = await JsonAsync(await admin.GetAsync($"/api/v1/admin/scans?organizationId={id}&from={tomorrow}"));
        scansLater.GetProperty("totalCount").GetInt32().ShouldBe(0);
        var onToday = await JsonAsync(await admin.GetAsync($"/api/v1/admin/organizations/{id}/subscription-on?date={Today:yyyy-MM-dd}"));
        onToday.GetProperty("status").GetString().ShouldBe("Paused");
        (await admin.GetAsync($"/api/v1/admin/organizations/{id}/subscription-on?date={Today.AddDays(-3):yyyy-MM-dd}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // CSV and PDF exports, never cached, and audited.
        using var csv = await admin.GetAsync($"/api/v1/admin/organizations/{id}/subscription-history/export?format=csv");
        csv.StatusCode.ShouldBe(HttpStatusCode.OK);
        csv.Content.Headers.ContentType!.MediaType.ShouldBe("text/csv");
        csv.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await csv.Content.ReadAsStringAsync()).ShouldContain("Status Active → Paused");

        using var pdf = await admin.GetAsync($"/api/v1/admin/organizations/{id}/subscription-history/export?format=pdf");
        pdf.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
        System.Text.Encoding.ASCII.GetString((await pdf.Content.ReadAsByteArrayAsync())[..5]).ShouldBe("%PDF-");

        using var scans = await admin.GetAsync($"/api/v1/admin/scans/export?format=pdf&organizationId={id}");
        scans.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var activity = await admin.GetAsync($"/api/v1/admin/activity/export?format=csv&organizationId={id}");
        (await activity.Content.ReadAsStringAsync()).ShouldContain("Subscription history exported (PDF");
        (await admin.GetAsync($"/api/v1/admin/activity/export?format=xml")).IsSuccessStatusCode.ShouldBeFalse();

        // Scan history summary: counts only.
        var summary = await JsonAsync(await admin.GetAsync($"/api/v1/admin/organizations/{id}/scan-summary"));
        summary.GetProperty("total").GetInt32().ShouldBe(summary.GetProperty("modules").EnumerateArray().Sum(m => m.GetProperty("scans").GetInt32()));
        (await admin.GetAsync($"/api/v1/admin/organizations/{Guid.NewGuid()}/scan-summary")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AdminEndpoints_RejectAnonymousAndCustomerUsers()
    {
        await using var app = NoMfa();
        using var anonymous = Client(app);
        (await anonymous.GetAsync("/api/v1/admin/organizations")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var admin = Client(app, await SuperAdminTokenAsync(app));
        var email = $"orgadmin-{Guid.NewGuid():N}@example.com";
        var (_, body) = await CreateOrganizationAsync(admin, NewOrganization($"Access Co {Guid.NewGuid():N}", new { name = "Org Admin", email }));
        var temporaryPassword = body.GetProperty("firstAdmin").GetProperty("temporaryPassword").GetString()!;

        // The invited Org Admin signs in on the customer surface – and is refused by every admin endpoint.
        using var customerClient = Client(app);
        var customerToken = await ActivateAsync(customerClient, "/api/v1/auth/login", email, temporaryPassword);
        using var customer = Client(app, customerToken);
        (await customer.GetAsync("/api/v1/admin/organizations")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await customer.GetAsync("/api/v1/admin/overview")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CreateOrganization_StoresEverything_AndIsListedSearchableAndAudited()
    {
        await using var app = NoMfa();
        using var admin = Client(app, await SuperAdminTokenAsync(app));
        var name = $"Northstar {Guid.NewGuid():N}";
        var (id, body) = await CreateOrganizationAsync(admin, NewOrganization(name, new { name = "Priya Mehta", email = $"priya-{Guid.NewGuid():N}@example.com" }));

        body.GetProperty("reference").GetString()!.ShouldStartWith($"ORG-{Today.Year}-");
        body.GetProperty("firstAdmin").GetProperty("temporaryPassword").GetString()!.Length.ShouldBe(TemporaryPassword.Length);

        var detail = await JsonAsync(await admin.GetAsync($"/api/v1/admin/organizations/{id}"));
        detail.GetProperty("plan").GetString().ShouldBe("Professional");
        detail.GetProperty("status").GetString().ShouldBe("Active");
        detail.GetProperty("endsOn").GetString().ShouldBe(Today.AddYears(1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        detail.GetProperty("amount").GetDecimal().ShouldBe(450000.50m);
        detail.GetProperty("usage").GetProperty("identifiers").GetInt32().ShouldBe(2);
        detail.GetProperty("usage").GetProperty("orgAdmins").GetInt32().ShouldBe(1);
        detail.GetProperty("allowances").GetProperty("analysts").GetInt32().ShouldBe(24); // Professional default
        detail.GetProperty("modules").GetArrayLength().ShouldBe(2);

        var list = await JsonAsync(await admin.GetAsync($"/api/v1/admin/organizations?search={Uri.EscapeDataString(name)}"));
        list.GetProperty("totalCount").GetInt32().ShouldBe(1);
        list.GetProperty("items")[0].GetProperty("rootDomain").GetString()!.ShouldEndWith(".example.com");

        var history = await JsonAsync(await admin.GetAsync($"/api/v1/admin/organizations/{id}/subscription-history"));
        history[0].GetProperty("action").GetString().ShouldBe("Created");

        var activity = await JsonAsync(await admin.GetAsync($"/api/v1/admin/activity?organizationId={id}"));
        activity.GetProperty("items").EnumerateArray().Select(a => a.GetProperty("action").GetString()).ShouldContain("organization.created");
        activity.GetProperty("items").EnumerateArray().Select(a => a.GetProperty("action").GetString()).ShouldContain("user.invited");
        // Never a temporary password in the audit log.
        activity.GetProperty("items").EnumerateArray().ShouldAllBe(a => !a.GetProperty("summary").GetString()!.Contains(body.GetProperty("firstAdmin").GetProperty("temporaryPassword").GetString()!));
    }

    [Fact]
    public async Task CreateOrganization_RejectsInvalidIdentifiers_UnknownModules_AndDuplicateNames()
    {
        await using var app = NoMfa();
        using var admin = Client(app, await SuperAdminTokenAsync(app));
        var name = $"Unique Co {Guid.NewGuid():N}";
        await CreateOrganizationAsync(admin, NewOrganization(name));

        using var duplicate = await admin.PostAsJsonAsync("/api/v1/admin/organizations", NewOrganization(name.ToUpperInvariant()));
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var badIdentifier = new
        {
            name = $"Bad Co {Guid.NewGuid():N}",
            plan = "Starter",
            term = "Trial",
            startsOn = Today,
            amount = 0,
            modules = new[] { "assetscope" },
            identifiers = new[] { new { type = "ip-address", value = "10.0.0.1" } }, // private range
        };
        (await admin.PostAsJsonAsync("/api/v1/admin/organizations", badIdentifier)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var unknownModule = new { name = $"Mod Co {Guid.NewGuid():N}", plan = "Starter", term = "Trial", startsOn = Today, amount = 0, modules = new[] { "not-a-module" } };
        (await admin.PostAsJsonAsync("/api/v1/admin/organizations", unknownModule)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        var paidTrial = new { name = $"Trial Co {Guid.NewGuid():N}", plan = "Starter", term = "Trial", startsOn = Today, amount = 10, modules = new[] { "assetscope" } };
        (await admin.PostAsJsonAsync("/api/v1/admin/organizations", paidTrial)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Allowances_AreEnforcedForSeatsAndCannotGoBelowUsage()
    {
        await using var app = NoMfa();
        using var admin = Client(app, await SuperAdminTokenAsync(app));
        var (id, _) = await CreateOrganizationAsync(admin, NewOrganization($"Seats Co {Guid.NewGuid():N}", allowances: new { orgAdmins = 1, analysts = 1, identifiers = 5 }));

        object Analyst() => new { organizationId = id, name = "Analyst", email = $"analyst-{Guid.NewGuid():N}@example.com", role = "Analyst" };
        using var first = await admin.PostAsJsonAsync("/api/v1/admin/users", Analyst());
        first.StatusCode.ShouldBe(HttpStatusCode.Created);

        using var second = await admin.PostAsJsonAsync("/api/v1/admin/users", Analyst());
        second.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(second)).GetProperty("code").GetString().ShouldBe("seat_allowance_reached");

        using var lower = await admin.PutAsJsonAsync($"/api/v1/admin/organizations/{id}", new
        {
            name = $"Seats Co {Guid.NewGuid():N}",
            onboardedOn = Today,
            modules = new[] { "assetscope" },
            allowances = new { orgAdmins = 1, analysts = 1, identifiers = 1 }, // 2 identifiers in use
        });
        lower.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(lower)).GetProperty("code").GetString().ShouldBe("allowance_below_usage");

        // A suspended user frees the seat; reactivating checks the allowance again.
        var userId = (await JsonAsync(first)).GetProperty("userId").GetGuid();
        (await admin.PostAsync($"/api/v1/admin/users/{userId}/suspend", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.PostAsJsonAsync("/api/v1/admin/users", Analyst())).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await admin.PostAsync($"/api/v1/admin/users/{userId}/reactivate", null)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Identifiers_CanBeAddedReviewedAndRemoved()
    {
        await using var app = NoMfa();
        using var admin = Client(app, await SuperAdminTokenAsync(app));
        var (id, _) = await CreateOrganizationAsync(admin, NewOrganization($"Scope Co {Guid.NewGuid():N}"));

        using var add = await admin.PostAsJsonAsync($"/api/v1/admin/organizations/{id}/identifiers", new
        {
            items = new[]
            {
                new { type = "ip-address", value = "8.8.8.8" },
                new { type = "ios-app-url", value = "https://apps.apple.com/app/id123456789" },
            },
        });
        add.StatusCode.ShouldBe(HttpStatusCode.OK, await add.Content.ReadAsStringAsync());

        var duplicate = await admin.PostAsJsonAsync($"/api/v1/admin/organizations/{id}/identifiers", new { items = new[] { new { type = "ip-address", value = "8.8.8.8" } } });
        duplicate.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var list = await JsonAsync(await admin.GetAsync($"/api/v1/admin/identifiers?organizationId={id}&pageSize=100"));
        list.GetProperty("totalCount").GetInt32().ShouldBe(4);
        var ip = list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("value").GetString() == "8.8.8.8");
        ip.GetProperty("status").GetString().ShouldBe("Verified"); // verified automatically when added
        ip.GetProperty("reviewNote").GetString().ShouldBe("Verified automatically when added in the CPanel.");
        ip.GetProperty("typeName").GetString().ShouldBe("IP Address");
        var ipId = ip.GetProperty("id").GetGuid();

        (await admin.PostAsJsonAsync($"/api/v1/admin/identifiers/{ipId}/review", new { approve = false, note = "" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync($"/api/v1/admin/identifiers/{ipId}/review", new { approve = true, note = "PoA on file" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var verified = await JsonAsync(await admin.GetAsync($"/api/v1/admin/identifiers?organizationId={id}&status=Verified&pageSize=100"));
        verified.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == ipId)
            .GetProperty("reviewNote").GetString().ShouldBe("PoA on file");

        (await admin.DeleteAsync($"/api/v1/admin/identifiers/{ipId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await JsonAsync(await admin.GetAsync($"/api/v1/admin/identifiers?organizationId={id}"))).GetProperty("totalCount").GetInt32().ShouldBe(3);

        // Removed rows stay in the database (soft delete) and the value can be added again.
        var stored = await factory.WithDbAsync(db => db.Identifiers.IgnoreQueryFilters().AsNoTracking().SingleAsync(i => i.Id == ipId));
        stored.IsDeleted.ShouldBeTrue();
        (await admin.PostAsJsonAsync($"/api/v1/admin/organizations/{id}/identifiers", new { items = new[] { new { type = "ip-address", value = "8.8.8.8" } } }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Subscription_RenewPauseResume_AndScanRulesFollowTheStatus()
    {
        await using var app = NoMfa();
        using var admin = Client(app, await SuperAdminTokenAsync(app));
        var (id, _) = await CreateOrganizationAsync(admin, NewOrganization($"Billing Co {Guid.NewGuid():N}"));

        // Renewal must end after the current end date.
        var tooShort = new { keepPackage = true, term = "OneYear", startsOn = Today.AddDays(-10), amount = 1000 };
        (await admin.PostAsJsonAsync($"/api/v1/admin/organizations/{id}/subscription/renew", tooShort)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        var renewal = new { keepPackage = true, term = "OneYear", startsOn = Today.AddYears(1), amount = 500000 };
        (await admin.PostAsJsonAsync($"/api/v1/admin/organizations/{id}/subscription/renew", renewal)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Scan now queues a real scan (202 Accepted, the Worker picks it up).
        (await admin.PostAsync($"/api/v1/admin/organizations/{id}/modules/assetscope/scan-requests", null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        (await admin.PostAsync($"/api/v1/admin/organizations/{id}/subscription/pause", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var paused = await JsonAsync(await admin.GetAsync($"/api/v1/admin/organizations/{id}"));
        paused.GetProperty("status").GetString().ShouldBe("Paused");
        paused.GetProperty("canScan").GetBoolean().ShouldBeFalse();

        using var blocked = await admin.PostAsync($"/api/v1/admin/organizations/{id}/modules/assetscope/scan-requests", null);
        blocked.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(blocked)).GetProperty("code").GetString().ShouldBe("scanning_blocked");

        // Modules that are not part of the subscription do not exist for this organisation.
        (await admin.PutAsJsonAsync($"/api/v1/admin/organizations/{id}/modules/mailshield/scan-mode", new { mode = "Auto" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await admin.PostAsync($"/api/v1/admin/organizations/{id}/subscription/resume", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await JsonAsync(await admin.GetAsync($"/api/v1/admin/organizations/{id}"))).GetProperty("status").GetString().ShouldBe("Active");

        var history = await JsonAsync(await admin.GetAsync($"/api/v1/admin/organizations/{id}/subscription-history"));
        history.EnumerateArray().Select(h => h.GetProperty("action").GetString()).ToArray().ShouldBe(new string?[] { "Resumed", "Paused", "Renewed", "Created" });

        // The renewal continued the running period: same start date, end date one year later.
        var renewed = await JsonAsync(await admin.GetAsync($"/api/v1/admin/organizations/{id}"));
        renewed.GetProperty("startsOn").GetString().ShouldBe(Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        renewed.GetProperty("endsOn").GetString().ShouldBe(Today.AddYears(2).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task DeleteOrganization_HidesItAndBlocksItsUsers()
    {
        await using var app = NoMfa();
        using var admin = Client(app, await SuperAdminTokenAsync(app));
        var email = $"gone-{Guid.NewGuid():N}@example.com";
        var (id, body) = await CreateOrganizationAsync(admin, NewOrganization($"Gone Co {Guid.NewGuid():N}", new { name = "Gone Admin", email }));
        var temporaryPassword = body.GetProperty("firstAdmin").GetProperty("temporaryPassword").GetString()!;

        (await admin.DeleteAsync($"/api/v1/admin/organizations/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.GetAsync($"/api/v1/admin/organizations/{id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var customer = Client(app);
        (await customer.PostAsJsonAsync("/api/v1/auth/login", new { email, password = temporaryPassword, captchaToken = FakeTurnstileVerifier.ValidToken }))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Takedowns_CanBeFiledListedAndUpdated()
    {
        await using var app = NoMfa();
        using var admin = Client(app, await SuperAdminTokenAsync(app));
        var (id, _) = await CreateOrganizationAsync(admin, NewOrganization($"Brand Co {Guid.NewGuid():N}"));

        using var filed = await admin.PostAsJsonAsync("/api/v1/admin/takedowns", new
        {
            organizationId = id,
            title = "Rogue mobile app",
            vector = "Rogue app detection",
            targetUrl = "https://play.google.com/store/apps/details?id=com.fake.app",
            priority = "Critical",
            dueOn = Today.AddDays(5),
        });
        filed.StatusCode.ShouldBe(HttpStatusCode.Created);
        var takedown = await JsonAsync(filed);
        takedown.GetProperty("reference").GetString()!.ShouldStartWith($"TKD-{Today.Year}-");

        (await admin.PutAsJsonAsync($"/api/v1/admin/takedowns/{takedown.GetProperty("id").GetGuid()}/status", new { status = "TakenDown", note = "Removed by store" }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var list = await JsonAsync(await admin.GetAsync($"/api/v1/admin/takedowns?organizationId={id}"));
        var item = list.GetProperty("items")[0];
        item.GetProperty("status").GetString().ShouldBe("TakenDown");
        item.GetProperty("latestNote").GetString().ShouldBe("Removed by store");
    }

    [Fact]
    public async Task AuditEntries_AreAppendOnly()
    {
        var entry = AuditEntry.Record(DateTimeOffset.UtcNow, null, null, "test.event", "Append-only check");
        await factory.WithDbAsync(async db =>
        {
            db.AuditEntries.Add(entry);
            return await db.SaveChangesAsync();
        });

        await Should.ThrowAsync<InvalidOperationException>(() => factory.WithDbAsync(async db =>
        {
            var stored = await db.AuditEntries.SingleAsync(e => e.Id == entry.Id);
            db.AuditEntries.Remove(stored);
            return await db.SaveChangesAsync();
        }));

        // Defence in depth: the database itself rejects changes, even with raw SQL that bypasses the application.
        var update = await Should.ThrowAsync<Npgsql.PostgresException>(() => factory.WithDbAsync(db =>
            db.Database.ExecuteSqlAsync($"UPDATE audit.entries SET summary = 'tampered' WHERE id = {entry.Id}")));
        update.SqlState.ShouldBe("42501");

        await Should.ThrowAsync<Npgsql.PostgresException>(() => factory.WithDbAsync(db =>
            db.Database.ExecuteSqlRawAsync("TRUNCATE tenancy.subscription_events")));
    }
}