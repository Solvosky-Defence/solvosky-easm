using System.IO.Compression;
using System.Text;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.BrandGuard.DomainImpersonation;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.UnitTests.Modules.BrandGuard;

/// <summary>Domain Impersonation's outside sources: certificate logs, newly registered domains, and the brand matching both use.</summary>
public sealed class LookalikeSourcesTests
{
    private static readonly DomainParts Kalupur = new("kalupur", "bank.in");
    private static readonly DomainParts Vsbank = new("vsbank", "in");

    [Theory]
    [InlineData("kalupurbanks.com", "kalupurbanks.com")]
    [InlineData("www.kalupurbank.com", "kalupurbank.com")]
    [InlineData("secure-kalupur-kyc.top", "secure-kalupur-kyc.top")]
    [InlineData("kalupurbank.zapto.xyz", "kalupurbank.zapto.xyz")]
    [InlineData("login.kalupurr.com", "kalupurr.com")]
    [InlineData("ka1upur.online", "ka1upur.online")]
    [InlineData("*.kalupur-net.shop", "kalupur-net.shop")]
    public void Brand_InTheNameOrASubdomainIsALookalike(string host, string expected) =>
        BrandMatch.Lookalike(Kalupur, host).ShouldBe(expected);

    [Theory]
    [InlineData("kalupur.bank.in")]
    [InlineData("netbanking.kalupur.bank.in")]
    [InlineData("example.com")]
    [InlineData("kalupur commercial coop. bank limited")]
    [InlineData("kaxxpur.com")]
    public void OwnNamesAndUnrelatedNamesAreNot(string host) => BrandMatch.Lookalike(Kalupur, host).ShouldBeNull();

    [Fact]
    public void ShortBrandsNeedMoreProof()
    {
        var sbi = new DomainParts("sbi", "co.in");

        BrandMatch.Lookalike(sbi, "sbi.xyz").ShouldBe("sbi.xyz");
        BrandMatch.Lookalike(sbi, "sbi-kyc.top").ShouldBe("sbi-kyc.top");
        BrandMatch.Lookalike(sbi, "sbinnc.lol").ShouldBeNull();
        BrandMatch.Lookalike(sbi, "sbi.zapto.xyz").ShouldBeNull();

        var hdfc = new DomainParts("hdfc", "bank.in");
        BrandMatch.Lookalike(hdfc, "hdfcergohealthrenew.in").ShouldBe("hdfcergohealthrenew.in");
        BrandMatch.Lookalike(hdfc, "hdfc.pcloud.host").ShouldBeNull();
        BrandMatch.Lookalike(hdfc, "hdfx.com").ShouldBeNull();
        BrandMatch.Lookalike(hdfc, "west88hdfc.com").ShouldBe("west88hdfc.com");
        BrandMatch.Lookalike(hdfc, "fhdfcek.cn").ShouldBeNull();
        BrandMatch.Lookalike(hdfc, "uchdfcac.motorcycles").ShouldBeNull();
    }

    [Fact]
    public void ABrandNamedHostOnSomeoneElsesDomainScoresOnItsOwnLabel()
    {
        LookalikeSimilarity.Score(Kalupur, "kalupurbank.zapto.xyz").ShouldBeGreaterThan(60);
        LookalikeSimilarity.Score(Kalupur, "kalupurbank.zapto.xyz").ShouldBeLessThan(LookalikeSimilarity.Score(Kalupur, "kalupurbank.bank.in"));
        LookalikeSimilarity.Score(Kalupur, "www.example.com").ShouldBeLessThan(40);
    }

    [Fact]
    public void Merge_AddsSeenNamesAndMarksGeneratedOnes()
    {
        var generated = new List<LookalikeCandidate> { new("vsbank.xyz", "vsbank.xyz", LookalikeGenerator.TldSwap) };
        var observed = new Dictionary<string, List<string>>(StringComparer.Ordinal)
        {
            ["vsbank.xyz"] = ["Certificate Transparency logs (crt.sh)"],
            ["vsbank-kyc.top"] = ["Newly registered domains list of 2026-12-17 (WhoisDS)"],
            ["vsbankrewards.com"] = ["Certificate Transparency logs (crt.sh)", "Newly registered domains list of 2026-12-16 (WhoisDS)"],
        };

        var merged = DomainImpersonationScanner.Merge(generated, observed);

        merged.Count.ShouldBe(3);
        merged[0].ShouldBe(generated[0] with { FoundIn = observed["vsbank.xyz"] });
        merged.Single(c => c.Domain == "vsbank-kyc.top").Technique.ShouldBe(LookalikeGenerator.NewRegistration);
        merged.Single(c => c.Domain == "vsbankrewards.com").Technique.ShouldBe(LookalikeGenerator.CertificateLog);
    }

    [Fact]
    public async Task CertificateLog_ReadsEveryNameOfTheAnswer()
    {
        const string Json = """
            [{"common_name":"bvsbank.com","name_value":"*.bvsbank.com\nbvsbank.com"},
             {"common_name":"www.vsbank.xyz","name_value":"www.vsbank.xyz"},
             {"common_name":"Kalupur Commercial Bank","name_value":"VSBANK-KYC.TOP"}]
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Json));

        var names = await CertificateLogSearch.ReadNamesAsync(stream, CancellationToken.None);

        names.ShouldBe(["*.bvsbank.com", "bvsbank.com", "www.vsbank.xyz", "vsbank-kyc.top", "kalupur commercial bank"], ignoreOrder: true);
        names.Select(n => BrandMatch.Lookalike(Vsbank, n)).Where(n => n is not null).Distinct().ShouldBe(["bvsbank.com", "vsbank.xyz", "vsbank-kyc.top"], ignoreOrder: true);
    }

    [Fact]
    public void NewDomains_ReadTheZipAndSkipInvalidLines()
    {
        var names = NewDomainFeed.ReadZip(Zip("domain-names.txt", "xb70z.cyou\r\nvsbank-kyc.top\nnot a domain\n\nhdfcergohealthrenew.in\n"));

        names.ShouldBe(["xb70z.cyou", "vsbank-kyc.top", "hdfcergohealthrenew.in"]);
        NewDomainFeed.ReadZip(Encoding.ASCII.GetBytes("<html>Not a zip</html>")).ShouldBeNull();
        NewDomainFeed.ReadZip(Zip("readme.md", "x")).ShouldBeNull();
    }

    [Fact]
    public void Rules_AHostOnSomeoneElsesDomainSaysSoInsteadOfARegistration()
    {
        var candidate = new LookalikeCandidate("kalupurbank.zapto.xyz", "kalupurbank.zapto.xyz", LookalikeGenerator.CertificateLog, ["Certificate Transparency logs (crt.sh)"]);
        var facts = new LookalikeFacts(
            candidate, Kalupur, "kalupur.bank.in", 72, ["203.0.113.7"], [], MxLookup.NoRecord,
            RegistrationCheck.NotChecked with { HostedUnder = "zapto.xyz" }, SiteCheck.NoWebsite, null, true, null,
            new DateTimeOffset(2026, 12, 18, 0, 0, 0, TimeSpan.Zero));

        var outcome = ImpersonationRules.Evaluate(facts);

        var cards = outcome.Evidence.Checks;
        cards.Single(c => c.Name == "Registration").Status.ShouldBe("Subdomain");
        cards.Single(c => c.Name == "Look-alike").Lines.ShouldContain("Found in: Certificate Transparency logs (crt.sh)");
        cards.Single(c => c.Name == "Look-alike").Lines.ShouldContain(l => l.StartsWith("Hosted under: zapto.xyz", StringComparison.Ordinal));
        outcome.Evidence.Columns["technique"].Text.ShouldBe(LookalikeGenerator.CertificateLog);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Low);
    }

    private static byte[] Zip(string entryName, string text)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(archive.CreateEntry(entryName).Open(), Encoding.UTF8);
            writer.Write(text);
        }

        return buffer.ToArray();
    }
}
