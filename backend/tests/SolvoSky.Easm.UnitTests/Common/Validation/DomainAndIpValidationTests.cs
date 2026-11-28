using SolvoSky.Easm.Application.Common.Validation;

namespace SolvoSky.Easm.UnitTests.Common.Validation;

public sealed class DomainAndIpValidationTests
{
    [Theory]
    [InlineData("example.com", "example.com")]
    [InlineData("EXAMPLE.com", "example.com")]
    [InlineData("api.sub.example.co.in", "api.sub.example.co.in")]
    [InlineData("example.com.", "example.com")]
    [InlineData("bücher.de", "xn--bcher-kva.de")]
    [InlineData("my-company.io", "my-company.io")]
    public void DomainName_AcceptsAndNormalizesValidDomains(string input, string expected)
    {
        DomainName.TryNormalize(input, out var normalized).ShouldBeTrue();
        normalized.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("example")]
    [InlineData("https://example.com")]
    [InlineData("example.com/path")]
    [InlineData("example.com:443")]
    [InlineData("user@example.com")]
    [InlineData("exa mple.com")]
    [InlineData("-bad.example.com")]
    [InlineData("bad-.example.com")]
    [InlineData("a..example.com")]
    [InlineData("*.example.com")]
    [InlineData("192.168.1.10")]
    [InlineData("example.c")]
    public void DomainName_RejectsInvalidDomains(string? input)
    {
        DomainName.TryNormalize(input, out _).ShouldBeFalse();
    }

    [Fact]
    public void DomainName_RejectsTooLongLabel()
    {
        DomainName.TryNormalize(new string('a', 64) + ".com", out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("1.1.1.1")]
    [InlineData("2606:4700:4700::1111")]
    public void IpAddress_PublicAddressesAreAccepted(string input)
    {
        IpAddressParser.TryParseStrict(input, out var ip).ShouldBeTrue();
        IpRanges.IsPublic(ip!).ShouldBeTrue();
    }

    [Theory]
    [InlineData("10.0.0.1")]
    [InlineData("127.0.0.1")]
    [InlineData("169.254.169.254")] // cloud metadata endpoint
    [InlineData("172.16.5.4")]
    [InlineData("192.168.1.1")]
    [InlineData("100.64.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("255.255.255.255")]
    [InlineData("::1")]
    [InlineData("fe80::1")]
    [InlineData("fd00::1")]
    [InlineData("2001:db8::1")]
    [InlineData("::ffff:10.0.0.1")] // IPv4-mapped private address
    public void IpAddress_NonPublicAddressesAreRejected(string input)
    {
        IpAddressParser.TryParseStrict(input, out var ip).ShouldBeTrue();
        IpRanges.IsPublic(ip!).ShouldBeFalse();
    }

    [Theory]
    [InlineData("127.1")]
    [InlineData("0x7f.0.0.1")]
    [InlineData("010.0.0.1")]
    [InlineData("2130706433")]
    [InlineData("1.2.3")]
    [InlineData("256.1.1.1")]
    [InlineData("fe80::1%eth0")]
    [InlineData("example.com")]
    public void IpAddress_AmbiguousOrInvalidFormatsAreRejected(string input)
    {
        IpAddressParser.TryParseStrict(input, out _).ShouldBeFalse();
    }
}
