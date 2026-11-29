using FluentValidation;

using SolvoSky.Easm.Application.Common.Paging;

namespace SolvoSky.Easm.UnitTests.Common.Paging;

public sealed class PagingTests
{
    [Theory]
    [InlineData(1, 25, true)]
    [InlineData(3, 100, true)]
    [InlineData(0, 25, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, 101, false)]
    [InlineData(1, 1000, false)]
    public void PagedQueryValidator_EnforcesPageAndPageSizeLimits(int page, int pageSize, bool expectedValid)
    {
        var result = new TestQueryValidator().Validate(new TestQuery { Page = page, PageSize = pageSize });

        result.IsValid.ShouldBe(expectedValid);
    }

    [Fact]
    public void PagedQueryValidator_RejectsControlCharactersInSearch()
    {
        var result = new TestQueryValidator().Validate(new TestQuery { Search = "api\u0000" });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(TestQuery.Search));
    }

    [Fact]
    public void PagedQueryValidator_RejectsTooLongSearch()
    {
        var result = new TestQueryValidator().Validate(new TestQuery { Search = new string('a', 101) });

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public void PageRequest_CalculatesSkip()
    {
        new PageRequest(3, 25).Skip.ShouldBe(50);
    }

    [Fact]
    public void PageRequest_RejectsOversizedPage()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new PageRequest(1, PageRequest.MaxPageSize + 1));
    }

    [Theory]
    [InlineData(0, 25, 0)]
    [InlineData(1, 25, 1)]
    [InlineData(25, 25, 1)]
    [InlineData(26, 25, 2)]
    public void PagedResult_CalculatesTotalPages(long total, int pageSize, int expectedPages)
    {
        new PagedResult<int>([], 1, pageSize, total).TotalPages.ShouldBe(expectedPages);
    }

    [Fact]
    public void CursorCodec_RoundTripsPosition()
    {
        var position = new CursorPosition(new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero), Guid.CreateVersion7());

        var cursor = CursorCodec.Encode(position);

        CursorCodec.Decode<CursorPosition>(cursor).ShouldBe(position);
        cursor.ShouldNotContain("+");
        cursor.ShouldNotContain("/");
    }

    [Theory]
    [InlineData("")]
    [InlineData("%%%not-base64%%%")]
    [InlineData("bm90LWpzb24")]
    public void CursorCodec_RejectsInvalidCursor(string cursor)
    {
        var exception = Should.Throw<ValidationException>(() => CursorCodec.Decode<CursorPosition>(cursor));

        exception.Errors.ShouldContain(e => e.PropertyName == "cursor");
    }

    [Fact]
    public void CursorCodec_RejectsOversizedCursor()
    {
        Should.Throw<ValidationException>(() => CursorCodec.Decode<CursorPosition>(new string('a', CursorCodec.MaxCursorLength + 1)));
    }

    public sealed record CursorPosition(DateTimeOffset LastSeen, Guid Id);

    private sealed class TestQuery : PagedQuery;

    private sealed class TestQueryValidator : PagedQueryValidator<TestQuery>;
}