using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.UnitTests.WatchList;

public sealed class DnsRecordSetTests
{
    [Fact]
    public void Clean_KeepsKnownTypesInOrder_WithoutDuplicatesOrControlCharacters()
    {
        var records = DnsRecordSet.Clean(
        [
            new DnsRecordEntry("TXT", "@", "v=spf1 -all\u0007", 300),
            new DnsRecordEntry("A", "www", "203.0.113.10", 3600),
            new DnsRecordEntry("A", "@", "203.0.113.10", 3600),
            new DnsRecordEntry("A", "@", "203.0.113.10", 60), // same record again
            new DnsRecordEntry("PTR", "@", "x", 1), // not collected
            new DnsRecordEntry("MX", "@", "   ", 1), // empty value
            new DnsRecordEntry("NS", "@", "ns1.bank.in", -5), // impossible TTL
            null,
        ]);

        records.Select(r => (r.Type, r.Name)).ShouldBe(new[] { ("A", "@"), ("A", "www"), ("NS", "@"), ("TXT", "@") });
        records[2].Ttl.ShouldBeNull();
        records[3].Value.ShouldBe("v=spf1 -all");
    }

    [Fact]
    public void Clean_CapsTheNumberAndLengthOfRecords()
    {
        var many = Enumerable.Range(0, DnsRecordSet.MaxRecords + 20).Select(i => new DnsRecordEntry("TXT", "@", $"value-{i:D4}", 60));
        DnsRecordSet.Clean(many).Count.ShouldBe(DnsRecordSet.MaxRecords);
        DnsRecordSet.Clean([new DnsRecordEntry("TXT", "@", new string('x', DnsRecordSet.ValueMaxLength + 1), 60)]).ShouldBeEmpty();
    }

    [Fact]
    public void Serialize_AndBack_GivesTheSameRecords_AndBadJsonGivesNone()
    {
        var json = DnsRecordSet.Serialize([new DnsRecordEntry("MX", "@", "10 mail.bank.in", 3600)]);
        DnsRecordSet.Deserialize(json).ShouldHaveSingleItem().ShouldBe(new DnsRecordEntry("MX", "@", "10 mail.bank.in", 3600));
        DnsRecordSet.Deserialize("{not json").ShouldBeEmpty();
        DnsRecordSet.Deserialize(null).ShouldBeEmpty();
    }

    [Fact]
    public void Asset_StoresTheRecordsAndWhenTheyWereCollected()
    {
        var now = new DateTimeOffset(2026, 12, 16, 5, 0, 0, TimeSpan.Zero);
        var asset = Asset.Discover(Guid.NewGuid(), AssetKind.Domain, "bank.in", "bank.in", null, baseline: true, now);
        asset.ObserveDnsRecords([new DnsRecordEntry("A", "@", "203.0.113.10", 3600)], now);

        asset.DnsCheckedAt.ShouldBe(now);
        DnsRecordSet.Deserialize(asset.DnsRecords).ShouldHaveSingleItem().Value.ShouldBe("203.0.113.10");
    }
}