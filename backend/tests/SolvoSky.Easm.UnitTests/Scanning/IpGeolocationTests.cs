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
}
