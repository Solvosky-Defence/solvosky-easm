using SolvoSky.Easm.Application.Scanning;

namespace SolvoSky.Easm.UnitTests.Scanning;

/// <summary>
/// Module regrouping (migration 000014): InfraSight merged into Asset Radar, Admin Portal moved to Surface Intelligence,
/// new Alert ID prefixes from the shown module and sub-module names.
/// </summary>
public sealed class ModuleRegroupingTests
{
    private static readonly string[] Scannable =
        [ScanModules.AssetScope, ScanModules.MailShield, ScanModules.SurfaceWatch, ScanModules.RepuTrac, ScanModules.VulnIntel];

    private static IEnumerable<string> AllSubModules => Scannable.SelectMany(ScanModules.SubModulesOf);

    /// <summary>Sub-modules added after the renaming (migration 000014): they never had a former prefix.</summary>
    private static readonly string[] AddedLater = [ScanModules.AppMisconfig];

    [Fact]
    public void AssetRadar_HoldsTheFormerInfraSightSubModules_AndScansAddresses()
    {
        ScanModules.SubModulesOf(ScanModules.AssetScope)
            .ShouldBe([ScanModules.SubdomainMapper, ScanModules.WhoisWatchGuard, ScanModules.TechStack, ScanModules.HistoricIp]);
        ScanModules.IdentifierTypes[ScanModules.AssetScope].ShouldContain(ScanModules.IpAddressType);
        ScanModules.IsScannable(ScanModules.InfraSight).ShouldBeFalse();
        ScanModules.SubModulesOf(ScanModules.InfraSight).ShouldBeEmpty();
    }

    [Fact]
    public void EverySubModule_BelongsToExactlyOneModule()
    {
        AllSubModules.Count().ShouldBe(AllSubModules.Distinct().Count());
    }

    [Fact]
    public void EveryScannedSubModule_HasANewAndAFormerPrefix_AndTheyNeverOverlap()
    {
        var current = AllSubModules.Select(ScanModules.ReferencePrefix).ToList();
        current.Distinct().Count().ShouldBe(current.Count);

        ScanModules.FormerReferencePrefixes.Keys.ShouldBe(AllSubModules.Except(AddedLater), ignoreOrder: true);
        ScanModules.FormerReferencePrefixes.Values.Distinct().Count().ShouldBe(ScanModules.FormerReferencePrefixes.Count);

        // Old and new prefixes are disjoint, so renaming references cannot clash with the unique Alert ID index.
        current.Intersect(ScanModules.FormerReferencePrefixes.Values).ShouldBeEmpty();
        current.ShouldAllBe(p => p.Length == 5 && p[2] == '-');
    }

    [Theory]
    [InlineData(ScanModules.SubdomainMapper, "AR-SD")]
    [InlineData(ScanModules.WhoisWatchGuard, "AR-WD")]
    [InlineData(ScanModules.HistoricIp, "AR-IH")]
    [InlineData(ScanModules.TechStack, "AR-TF")]
    [InlineData(ScanModules.EmailSpoofing, "MD-ES")]
    [InlineData(ScanModules.OpenPorts, "SI-PE")]
    [InlineData(ScanModules.CertPulse, "SI-SC")]
    [InlineData(ScanModules.AdminPortal, "SI-AE")]
    [InlineData(ScanModules.DomainReputation, "TR-DR")]
    [InlineData(ScanModules.LibraryScanner, "VR-VL")]
    [InlineData(ScanModules.AppMisconfig, "VR-AM")]
    public void Prefix_FollowsTheShownNames(string subModule, string prefix) =>
        ScanModules.ReferencePrefix(subModule).ShouldBe(prefix);

    [Theory]
    [InlineData(ScanModules.AssetScope, ScanModules.TechStack, ScanModules.InfraSight)]
    [InlineData(ScanModules.AssetScope, ScanModules.HistoricIp, ScanModules.InfraSight)]
    [InlineData(ScanModules.SurfaceWatch, ScanModules.AdminPortal, ScanModules.VulnIntel)]
    [InlineData(ScanModules.AssetScope, ScanModules.SubdomainMapper, ScanModules.AssetScope)]
    [InlineData(ScanModules.VulnIntel, ScanModules.Vulnerabilities, ScanModules.VulnIntel)]
    public void FingerprintModule_KeepsTheFormerModuleOfMovedSubModules(string module, string subModule, string expected) =>
        ScanModules.FingerprintModule(module, subModule).ShouldBe(expected);
}