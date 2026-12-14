using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.UnitTests.Common;

/// <summary>Module table search and column filters: they match every value the table shows, and only that.</summary>
public sealed class FindingSearchTests
{
    private static readonly FindingRawRow Row = new(
        Guid.NewGuid(), "SW-OP-2612-0024", "surfacewatch", "open-ports", FindingSeverity.Medium, FindingStatus.Open,
        "SSH open on 68.183.86.240", null, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, 0, "68.183.86.240",
        AssetState.Active, [], null, null, null, null);

    private static readonly Dictionary<string, object?> Data = new(StringComparer.Ordinal)
    {
        ["asset"] = "68.183.86.240",
        ["hosts"] = new[] { "vpn.example.com", "mail.example.com" },
        ["port"] = 22,
        ["service"] = "SSH",
        ["serviceTone"] = "warn",
    };

    [Theory]
    [InlineData("ssh")] // a column value, any case
    [InlineData("mail.example")] // an item of a list column
    [InlineData("22")] // a number column
    [InlineData("SW-OP-2612")] // the Alert ID
    [InlineData("medium")] // the severity
    [InlineData("open")] // the status
    [InlineData("")] // no search
    public void Search_FindsEveryShownValue(string search) =>
        FindingSearch.Matches(Row, Data, search, []).ShouldBeTrue();

    [Theory]
    [InlineData("warn")] // tones are colours, not shown text
    [InlineData("ftp")]
    public void Search_IgnoresWhatIsNotShown(string search) =>
        FindingSearch.Matches(Row, Data, search, []).ShouldBeFalse();

    [Fact]
    public void ColumnFilters_MatchTheWholeValue_AndAllMustPass()
    {
        FindingSearch.Matches(Row, Data, null, [new("service", "ssh")]).ShouldBeTrue();
        FindingSearch.Matches(Row, Data, null, [new("hosts", "vpn.example.com"), new("port", "22")]).ShouldBeTrue();
        FindingSearch.Matches(Row, Data, null, [new("service", "SS")]).ShouldBeFalse(); // not a part of a value
        FindingSearch.Matches(Row, Data, null, [new("service", "SSH"), new("port", "80")]).ShouldBeFalse();
        FindingSearch.Matches(Row, Data, null, [new("unknown", "x")]).ShouldBeFalse();
    }

    [Theory]
    [InlineData("service:SSH", true)]
    [InlineData("ipVersion:IPv4", true)]
    [InlineData("service:", false)]
    [InlineData(":SSH", false)]
    [InlineData("bad-key:x", false)]
    [InlineData("service:line\nbreak", false)]
    [InlineData(null, false)]
    public void Filters_AreParsedStrictly(string? text, bool valid) =>
        FindingSearch.TryParse(text, out _).ShouldBe(valid);

    [Fact]
    public void Options_CountEachValueOncePerRow_MostCommonFirst()
    {
        var rows = new[]
        {
            Data,
            new Dictionary<string, object?>(StringComparer.Ordinal) { ["service"] = "HTTP", ["hosts"] = new[] { "vpn.example.com" } },
            new Dictionary<string, object?>(StringComparer.Ordinal) { ["service"] = "http", ["hosts"] = Array.Empty<string>() },
            new Dictionary<string, object?>(StringComparer.Ordinal) { ["service"] = "—" },
        };

        var options = FindingSearch.Options(rows, ["service", "hosts", "bad key"]);

        options.Keys.ShouldBe(["service", "hosts"], ignoreOrder: true);
        options["service"].Select(o => (o.Name, o.Value)).ShouldBe([("HTTP", 2L), ("SSH", 1L)]);
        options["hosts"].First().ShouldBe(new CountDto("vpn.example.com", 2));
    }
}