using Shouldly;

using SolvoSky.Easm.Application.Modules.InfraSight;

using Xunit;

namespace SolvoSky.Easm.UnitTests.Modules.InfraSight;

public sealed class TechFingerprintLifecycleTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);

    [Fact]
    public void CountsEndOfLifeOutdatedAndApproaching()
    {
        const string evidence = """
            {"technologies":[
              {"name":"ASP.NET","lifecycle":"End-of-life"},
              {"name":"PHP","lifecycle":"End-of-life"},
              {"name":"jQuery","lifecycle":"Outdated"},
              {"name":"Nginx","lifecycle":"Supported","supportEnds":"2027-03-01"},
              {"name":"Bootstrap","lifecycle":"Detected"}
            ]}
            """;
        TechStackColumns.Lifecycle(evidence, Today).ShouldBe(["2 EOL", "1 Outdated", "1 EOL approaching"]);
    }

    [Fact]
    public void AllSupportedOrNotVerifiable()
    {
        TechStackColumns.Lifecycle("""{"technologies":[{"lifecycle":"Up to date"},{"lifecycle":"Supported","supportEnds":"2029-01-01"}]}""", Today)
            .ShouldBe(["All supported"]);
        TechStackColumns.Lifecycle("""{"technologies":[{"lifecycle":"Version hidden"}]}""", Today).ShouldBe(["Not verifiable"]);
        TechStackColumns.Lifecycle("not json", Today).ShouldBe(["Not verifiable"]);
    }

    [Fact]
    public void ReadsOlderRowsFromTheirCards()
    {
        const string evidence = """
            {"checks":[
              {"name":"Web response","status":"HTTP 200","lines":[]},
              {"name":"ASP.NET 4.0","status":"End-of-life","lines":[]},
              {"name":"Nginx 1.26","status":"Supported","lines":["Nginx 1.26 is supported until 2027-01-31."]}
            ]}
            """;
        TechStackColumns.Lifecycle(evidence, Today).ShouldBe(["1 EOL", "1 EOL approaching"]);
    }
}