using System.Text;

using Shouldly;

using SolvoSky.Easm.Infrastructure.Modules.MailShield.Bimi;

using Xunit;

namespace SolvoSky.Easm.UnitTests.Modules.MailShield;

public sealed class BimiLogoImageTests
{
    [Fact]
    public void SmallSvg_IsKeptAsDataUri()
    {
        var svg = Encoding.UTF8.GetBytes("<svg version=\"1.2\" baseProfile=\"tiny-ps\"><title>Brand</title></svg>");
        BimiChecks.StoredImage(svg).ShouldBe("data:image/svg+xml;base64," + Convert.ToBase64String(svg));
    }

    [Fact]
    public void ScriptLargeOrNotSvg_IsNotKept()
    {
        BimiChecks.StoredImage(Encoding.UTF8.GetBytes("<svg><script>alert(1)</script></svg>")).ShouldBeNull();
        BimiChecks.StoredImage(Encoding.UTF8.GetBytes("<html></html>")).ShouldBeNull();
        BimiChecks.StoredImage(Encoding.UTF8.GetBytes("<svg>" + new string('a', BimiChecks.MaxStoredLogoBytes) + "</svg>")).ShouldBeNull();
    }

    [Theory]
    [InlineData("Registered Mark", "VMC")]
    [InlineData("Government Mark", "VMC")]
    [InlineData("Prior Use Mark", "CMC")]
    [InlineData("Modified Registered Mark", "CMC")]
    [InlineData("Something else", null)]
    [InlineData(null, null)]
    public void MarkKind_FromMarkType(string? markType, string? expected) =>
        BimiChecks.MarkKind(markType).ShouldBe(expected);

    [Fact]
    public void MarkKind_ReadsTheSubjectAttribute()
    {
        var subject = new System.Security.Cryptography.X509Certificates.X500DistinguishedName("CN=Brand, 1.3.6.1.4.1.53087.1.13=Prior Use Mark");
        BimiChecks.MarkKind(subject).ShouldBe("CMC");
    }
}