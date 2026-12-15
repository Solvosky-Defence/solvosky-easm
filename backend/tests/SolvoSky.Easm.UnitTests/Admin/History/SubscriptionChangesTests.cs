using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Admin.History;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.UnitTests.Admin.History;

public sealed class SubscriptionChangesTests
{
    private static readonly Func<string, string> Names = code => code switch
    {
        "assetscope" => "Asset Radar",
        "mailshield" => "Mail Defense",
        "brandguard" => "Brand Defense",
        _ => code,
    };

    private static SubscriptionEventDto Entry(
        PlanTier plan = PlanTier.Professional,
        string[]? modules = null,
        decimal amount = 50_000m,
        SubscriptionStatus status = SubscriptionStatus.Active,
        int analysts = 5,
        DateOnly? endsOn = null) =>
        new(
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch,
            SubscriptionAction.Updated,
            plan,
            modules ?? ["assetscope"],
            SubscriptionTerm.OneYear,
            new DateOnly(2026, 1, 1),
            endsOn ?? new DateOnly(2026, 12, 31),
            amount,
            status,
            new AllowancesDto(1, analysts, 20),
            null,
            []);

    [Fact]
    public void FirstEntry_DescribesTheNewSubscription()
    {
        var changes = SubscriptionChanges.Describe(null, Entry(), Names);

        changes[0].ShouldBe("Subscription created: Professional, 1 year, 1 Jan 2026 – 31 Dec 2026");
        changes[1].ShouldBe("Modules: Asset Radar");
        changes[2].ShouldBe("Amount ₹50,000");
    }

    [Fact]
    public void Changes_AreListedInPlainWords_WithModuleNames()
    {
        var before = Entry(modules: ["assetscope", "brandguard"]);
        var after = Entry(plan: PlanTier.Enterprise, modules: ["assetscope", "mailshield"], amount: 75_000m, analysts: 10, endsOn: new DateOnly(2027, 12, 31));

        SubscriptionChanges.Describe(before, after, Names).ShouldBe(
        [
            "Plan Professional → Enterprise",
            "Modules added: Mail Defense",
            "Modules removed: Brand Defense",
            "Period 1 Jan 2026 – 31 Dec 2026 → 1 Jan 2026 – 31 Dec 2027",
            "Amount ₹50,000 → ₹75,000",
            "Analyst seats 5 → 10",
        ]);
    }

    [Fact]
    public void StatusChanges_AndUnchangedEntries_AreClear()
    {
        var active = Entry();

        SubscriptionChanges.Describe(active, Entry(status: SubscriptionStatus.Paused), Names).ShouldBe(["Status Active → Paused"]);
        SubscriptionChanges.Describe(active, Entry(), Names).ShouldBe(["No change to the subscription"]);
    }

    [Fact]
    public void UnknownModuleCodes_AreShownAsTheyAre()
    {
        SubscriptionChanges.Modules(["infrasight"], Names).ShouldBe("infrasight");
        SubscriptionChanges.Modules([], Names).ShouldBe("none");
    }
}