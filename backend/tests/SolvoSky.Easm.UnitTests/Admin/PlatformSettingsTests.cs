using SolvoSky.Easm.Application.Settings;
using SolvoSky.Easm.Domain.Catalog;

namespace SolvoSky.Easm.UnitTests.Admin;

/// <summary>Limits and value handling of CPanel → Platform settings (saving is covered by the API tests).</summary>
public sealed class PlatformSettingsTests
{
    private static readonly UpdateScanningSettingsRequest ValidScanning = new(10, false, 24, 2, 50, 20, true, true, true);

    [Theory]
    [InlineData(1, 1, "Asia/Kolkata", true)]
    [InlineData(90, 72, "UTC", true)]
    [InlineData(0, 24, "Asia/Kolkata", false)]
    [InlineData(91, 24, "Asia/Kolkata", false)]
    [InlineData(15, 73, "Asia/Kolkata", false)]
    [InlineData(15, 24, "Mars/Olympus", false)]
    public void GeneralSettings_AreCheckedAgainstTheirLimits(int trialDays, int hours, string timeZone, bool valid) =>
        new UpdateGeneralSettingsRequestValidator().Validate(new UpdateGeneralSettingsRequest(trialDays, hours, timeZone)).IsValid.ShouldBe(valid);

    [Fact]
    public void ScanningSettings_RefuseUnsafeSpeeds()
    {
        var validator = new UpdateScanningSettingsRequestValidator();

        validator.Validate(ValidScanning).IsValid.ShouldBeTrue();
        validator.Validate(ValidScanning with { DnsPerSecond = 201 }).IsValid.ShouldBeFalse();
        validator.Validate(ValidScanning with { HttpPerSecond = 51 }).IsValid.ShouldBeFalse();
        validator.Validate(ValidScanning with { ParallelScans = 9 }).IsValid.ShouldBeFalse();
        validator.Validate(ValidScanning with { AutoIntervalHours = 5 }).IsValid.ShouldBeFalse();
        validator.Validate(ValidScanning with { DailyManualLimit = 0 }).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void EveryTimeZone_IsKnownToDotNet() =>
        DisplayTimeZones.All.All(z => TimeZoneInfo.TryFindSystemTimeZoneById(z, out _)).ShouldBeTrue();

    [Fact]
    public void SettingValues_PreferStoredOnes_AndStayInsideTheLimits()
    {
        var definition = SettingDefinitions.DnsPerSecond;
        var defaults = new Dictionary<string, string> { [definition.Key] = "40" };

        Values(defaults).Number(definition).ShouldBe(40);
        Values(defaults, "60").Number(definition).ShouldBe(60);
        Values(defaults, "9999").Number(definition).ShouldBe(definition.Max);
        Values(defaults).IsStored(definition).ShouldBeFalse();
    }

    [Fact]
    public void PlatformSetting_RejectsValuesOfAnotherType()
    {
        Should.Throw<ArgumentException>(() => PlatformSetting.Create("scanning.port-scan", SettingValueType.Boolean, "yes", "Port scan"));
        Should.Throw<ArgumentException>(() => PlatformSetting.Create("scanning.dns-per-second", SettingValueType.Integer, "fast", "DNS"));
    }

    [Fact]
    public void PlanModules_AreStoredAsCodes_AndAnEmptySelectionIsKept()
    {
        PlanDefinition.ModuleCodes(PlanDefinition.ModulesText(["assetscope", "mailshield"])).ShouldBe(new[] { "assetscope", "mailshield" });
        PlanDefinition.ModuleCodes(PlanDefinition.ModulesText([])).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(1, 0, 1, true)]
    [InlineData(0, 0, 1, false)]
    [InlineData(1, -1, 1, false)]
    [InlineData(1, 0, 0, false)]
    [InlineData(1, 0, 100_001, false)]
    public void PlanAllowances_AreCheckedAgainstTheirLimits(int orgAdmins, int analysts, int identifiers, bool valid) =>
        new UpdatePlanRequestValidator().Validate(new UpdatePlanRequest(orgAdmins, analysts, identifiers, [])).IsValid.ShouldBe(valid);

    [Fact]
    public void AtLeastOneIdentifierType_MustStayOn()
    {
        var validator = new UpdateIdentifierTypesRequestValidator();

        validator.Validate(new UpdateIdentifierTypesRequest([new("domain", "Domain", true), new("keyword", "Keyword", false)])).IsValid.ShouldBeTrue();
        validator.Validate(new UpdateIdentifierTypesRequest([new("domain", "Domain", false)])).IsValid.ShouldBeFalse();
    }

    private static SettingValues Values(Dictionary<string, string> defaults, string? stored = null)
    {
        var definition = SettingDefinitions.DnsPerSecond;
        var rows = new Dictionary<string, PlatformSetting>();
        if (stored is not null)
        {
            rows[definition.Key] = PlatformSetting.Create(definition.Key, definition.Type, stored, definition.Description);
        }

        return new SettingValues(rows, defaults);
    }
}