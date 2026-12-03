using System.Text;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning.Geo;

namespace SolvoSky.Easm.UnitTests.Scanning;

/// <summary>Global Threat Map: reading the geolocation answer and keeping only valid public data.</summary>
public sealed class IpGeolocationTests
{
    private static GeoLookup Parse(string json) => IpApiGeolocator.Parse(Encoding.UTF8.GetBytes(json));

    [Fact]
    public void Parse_ReadsLocationAndNetwork()
    {
        var result = Parse("""
            {"ip":"8.8.8.8","city":"Mountain View","region":"California","country_code":"US","country_name":"United States",
             "latitude":37.42301,"longitude":-122.083352,"asn":"AS15169","org":"GOOGLE"}
            """);

        result.Found.ShouldBeTrue();
        result.City.ShouldBe("Mountain View");
        result.CountryCode.ShouldBe("US");
        result.Latitude.ShouldBe(37.42301);
        result.Longitude.ShouldBe(-122.083352);
        result.Asn.ShouldBe("AS15169");
        result.Network.ShouldBe("GOOGLE");
    }

    [Fact]
    public void Parse_RecognisesRateLimitAndErrors()
    {
        Parse("""{"error":true,"reason":"RateLimited"}""").RateLimited.ShouldBeTrue();
        Parse("""{"error":true,"reason":"Reserved IP Address","reserved":true}""").Found.ShouldBeFalse();
        Parse("[]").Found.ShouldBeFalse();
    }

    [Theory]
    [InlineData("8.8.8.8", "8.8.8.8")]
    [InlineData("10.0.0.1", null)]
    [InlineData("192.168.1.10", null)]
    [InlineData("not-an-ip", null)]
    public void Canonical_KeepsPublicAddressesOnly(string input, string? expected) =>
        IpGeolocationRefresher.Canonical(input).ShouldBe(expected);

    [Fact]
    public void Location_RejectsImpossibleCoordinates()
    {
        var location = IpLocation.For("8.8.8.8");
        location.Apply("test", "us", "United States", null, "X\u0007Y", 120, 500, null, null, DateTimeOffset.UtcNow);

        location.Failed.ShouldBeTrue();
        location.Latitude.ShouldBeNull();
        location.CountryCode.ShouldBe("US");
        location.City.ShouldBe("XY"); // control characters removed
    }

    [Fact]
    public void IpInfo_ReadsLocationAndSplitsTheNetwork()
    {
        var result = IpInfoGeolocator.Parse(Encoding.UTF8.GetBytes("""
            {"ip":"3.109.135.188","city":"Mumbai","region":"Maharashtra","country":"IN","loc":"19.0728,72.8826","org":"AS16509 Amazon.com, Inc."}
            """));

        result.Found.ShouldBeTrue();
        result.City.ShouldBe("Mumbai");
        result.Country.ShouldBe("India");
        result.Latitude.ShouldBe(19.0728);
        result.Asn.ShouldBe("AS16509");
        result.Network.ShouldBe("Amazon.com, Inc.");
        IpInfoGeolocator.Parse(Encoding.UTF8.GetBytes("""{"ip":"10.0.0.1","bogon":true}""")).Found.ShouldBeFalse();
    }

    [Fact]
    public void FreeIpApi_ReadsLocation_AndTreatsZeroZeroAsUnknown()
    {
        FreeIpApiGeolocator.Parse(Encoding.UTF8.GetBytes("""
            {"latitude":19.07,"longitude":72.87,"countryName":"India","countryCode":"IN","cityName":"Mumbai","regionName":"Maharashtra"}
            """)).City.ShouldBe("Mumbai");
        FreeIpApiGeolocator.Parse(Encoding.UTF8.GetBytes("""{"latitude":0,"longitude":0}""")).Found.ShouldBeFalse();
    }

    [Fact]
    public async Task Chain_SkipsARateLimitedService_AndUsesTheNext()
    {
        var limited = new FakeProvider("a", GeoLookup.Limited);
        var found = new FakeProvider("b", new GeoLookup(true, false, City: "Mumbai", Latitude: 19, Longitude: 72));
        var chain = new ChainedGeolocator([limited, found]);

        (await chain.LookupAsync(System.Net.IPAddress.Parse("8.8.8.8"), CancellationToken.None)).Source.ShouldBe("b");
        (await chain.LookupAsync(System.Net.IPAddress.Parse("8.8.4.4"), CancellationToken.None)).City.ShouldBe("Mumbai");
        limited.Calls.ShouldBe(1); // not asked again in the same run

        var allLimited = new ChainedGeolocator([new FakeProvider("a", GeoLookup.Limited)]);
        (await allLimited.LookupAsync(System.Net.IPAddress.Parse("8.8.8.8"), CancellationToken.None)).RateLimited.ShouldBeTrue();
    }

    private sealed class FakeProvider(string source, GeoLookup answer) : IGeoProvider
    {
        public int Calls { get; private set; }

        public string Source => source;

        public Task<GeoLookup> LookupAsync(System.Net.IPAddress address, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(answer);
        }
    }
}
