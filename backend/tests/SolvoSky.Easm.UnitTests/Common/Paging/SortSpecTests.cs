using FluentValidation;
using SolvoSky.Easm.Application.Common.Paging;

namespace SolvoSky.Easm.UnitTests.Common.Paging;

public sealed class SortSpecTests
{
    private static readonly string[] Allowed = ["lastSeen", "severity", "name"];

    [Fact]
    public void Parse_WithoutSort_UsesDefaultAndAppendsTieBreaker()
    {
        var spec = SortSpec.Parse(null, Allowed, "-lastSeen");

        spec.Fields.Count.ShouldBe(2);
        spec.Fields[0].ShouldBe(new SortField("lastSeen", Descending: true));
        spec.Fields[1].ShouldBe(new SortField("id", Descending: true));
    }

    [Fact]
    public void Parse_IsCaseInsensitiveAndReturnsCanonicalNames()
    {
        var spec = SortSpec.Parse("SEVERITY,-Name", Allowed, "-lastSeen");

        spec.Fields[0].ShouldBe(new SortField("severity", Descending: false));
        spec.Fields[1].ShouldBe(new SortField("name", Descending: true));
        spec.Fields[2].Field.ShouldBe("id");
    }

    [Theory]
    [InlineData("password")]
    [InlineData("name;drop table users")]
    [InlineData("name,name")]
    [InlineData("name,severity,lastSeen,name")]
    public void Parse_WithInvalidSort_ThrowsValidationErrorOnSortField(string sort)
    {
        var exception = Should.Throw<ValidationException>(() => SortSpec.Parse(sort, Allowed, "-lastSeen"));

        exception.Errors.ShouldContain(e => e.PropertyName == "sort");
    }

    [Fact]
    public void Parse_ErrorMessage_DoesNotEchoRequestedField()
    {
        var exception = Should.Throw<ValidationException>(() => SortSpec.Parse("<script>", Allowed, "-lastSeen"));

        exception.Errors.ShouldAllBe(e => !e.ErrorMessage.Contains("<script>"));
    }
}
