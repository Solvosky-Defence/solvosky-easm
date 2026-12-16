using System.Text;

using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.UnitTests.Scanning;

public sealed class DnsRecordCollectorTests
{
    private static DnsResponse Parse(string json) => DohParser.Parse(Encoding.UTF8.GetBytes(json));

    [Fact]
    public void Parser_KeepsTheTtl_AndReadsCaaAndSoaAsCleanText()
    {
        var response = Parse("""
            {"Status":0,"Answer":[
              {"name":"bank.in.","type":257,"TTL":300,"data":"0 issue \"letsencrypt.org\""},
              {"name":"bank.in.","type":6,"TTL":900,"data":"ns1.bank.in. admin.bank.in. 2026121601 7200 3600 1209600 300"},
              {"name":"bank.in.","type":1,"data":"203.0.113.10"},
              {"name":"bank.in.","type":257,"TTL":-4,"data":"0 issue \"x\u0007\""}
            ]}
            """);

        response.Answers.Count.ShouldBe(4);
        response.Answers[0].ShouldBe(new DnsAnswer("bank.in", DnsRecordType.CAA, "0 issue \"letsencrypt.org\"", null, 300));
        response.Answers[1].Type.ShouldBe(DnsRecordType.SOA);
        response.Answers[1].Ttl.ShouldBe(900);
        response.Answers[2].Ttl.ShouldBeNull(); // no TTL sent
        response.Answers[3].Ttl.ShouldBeNull(); // impossible TTL dropped
        response.Answers[3].Data.ShouldBe("0 issue \"x\"");
        DohParser.RecordText(new string('a', DohParser.MaxRecordTextLength + 1)).ShouldBeNull();
    }

    [Fact]
    public async Task Collect_AsksEveryType_FallsBackToCloudflare_AndNamesRecordsRelativeToTheHost()
    {
        var doh = new FakeDoh();
        doh.Google[DnsRecordType.A] = new DnsResponse(DnsOutcome.NoError, [new DnsAnswer("bank.in", DnsRecordType.A, "203.0.113.10", null, 3600)]);
        doh.Google[DnsRecordType.MX] = DnsResponse.Failed;
        doh.Cloudflare[DnsRecordType.MX] = new DnsResponse(DnsOutcome.NoError, [new DnsAnswer("bank.in", DnsRecordType.MX, "mail.bank.in", 10, 300)]);
        doh.Google[DnsRecordType.CNAME] = new DnsResponse(DnsOutcome.NoError, [new DnsAnswer("www.bank.in", DnsRecordType.CNAME, "bank.in", null, 60)]);

        var records = await DnsRecordCollector.CollectAsync(doh, "bank.in", default);

        records!.Select(r => $"{r.Type} {r.Name} {r.Value} {r.Ttl}").ShouldBe(new[]
        {
            "A @ 203.0.113.10 3600",
            "MX @ 10 mail.bank.in 300",
            "CNAME www bank.in 60",
        });
        doh.Asked.Count(q => q.Provider == DohProvider.Google).ShouldBe(8); // every type
        doh.Asked.ShouldContain((DohProvider.Cloudflare, DnsRecordType.MX)); // only where Google failed
        doh.Asked.Count(q => q.Provider == DohProvider.Cloudflare).ShouldBe(1);
    }

    [Fact]
    public async Task Collect_KeepsThePreviousRecords_WhenNothingCouldBeAnswered()
    {
        var doh = new FakeDoh { Default = DnsResponse.Failed };
        (await DnsRecordCollector.CollectAsync(doh, "bank.in", default)).ShouldBeNull();
    }

    [Fact]
    public void RelativeName_IsAnAtForTheHostAndTheLabelInFrontOtherwise()
    {
        DnsRecordCollector.RelativeName("bank.in", "bank.in").ShouldBe("@");
        DnsRecordCollector.RelativeName("www.bank.in", "bank.in").ShouldBe("www");
        DnsRecordCollector.RelativeName("other.example", "bank.in").ShouldBe("other.example");
        DnsRecordCollector.RelativeName("notbank.in", "bank.in").ShouldBe("notbank.in");
    }

    private sealed class FakeDoh : IDnsOverHttps
    {
        public Dictionary<DnsRecordType, DnsResponse> Google { get; } = new();

        public Dictionary<DnsRecordType, DnsResponse> Cloudflare { get; } = new();

        public DnsResponse Default { get; init; } = new(DnsOutcome.NoError, []);

        public List<(DohProvider Provider, DnsRecordType Type)> Asked { get; } = [];

        public Task<DnsResponse> QueryAsync(DohProvider provider, string name, DnsRecordType type, CancellationToken cancellationToken)
        {
            Asked.Add((provider, type));
            var answers = provider == DohProvider.Google ? Google : Cloudflare;
            return Task.FromResult(answers.GetValueOrDefault(type, Default));
        }
    }
}