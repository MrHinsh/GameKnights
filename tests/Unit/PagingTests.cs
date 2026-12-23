using GameKnights.Api.Client.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit;

/// <summary>T008, FR-101-6: one page is 25 or 50 rows, pages count from 1, past the end gives the last page, and no paging gives today's whole list.</summary>
[Trait("Category", "Unit")]
public class PagingTests
{
    private static readonly IReadOnlyList<int> Sixty = Enumerable.Range(1, 60).ToList();

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData(1, 60, 25, 1)]
    [InlineData(3, 60, 25, 3)]
    [InlineData(4, 60, 25, 3)]
    [InlineData(99, 60, 50, 2)]
    [InlineData(0, 60, 25, 1)]
    [InlineData(-5, 60, 25, 1)]
    [InlineData(2, 0, 25, 1)]
    [InlineData(2, 25, 25, 1)]
    public void The_page_is_clamped_between_the_first_and_the_last(int page, int total, int pageSize, int expected)
    {
        Assert.Equal(expected, Paging.Clamp(page, total, pageSize));
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData(25, true)]
    [InlineData(50, true)]
    [InlineData(10, false)]
    [InlineData(0, false)]
    [InlineData(100, false)]
    public void Only_25_or_50_rows_make_a_page(int pageSize, bool allowed)
    {
        Assert.Equal(allowed, Paging.IsAllowedPageSize(pageSize));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void No_paging_asked_for_gives_every_row_as_today()
    {
        var result = Paging.Page(Sixty, null, null);

        Assert.True(result.IsSuccess);
        Assert.Equal(60, result.Value!.Items.Count);
        Assert.Equal(60, result.Value.Total);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void A_page_past_the_end_gives_the_last_page_with_the_total()
    {
        var result = Paging.Page(Sixty, 9, 25).Value!;

        Assert.Equal(3, result.Page);
        Assert.Equal(25, result.PageSize);
        Assert.Equal(60, result.Total);
        Assert.Equal(Enumerable.Range(51, 10), result.Items);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void A_size_alone_gives_the_first_page()
    {
        var result = Paging.Page(Sixty, null, 50).Value!;

        Assert.Equal(1, result.Page);
        Assert.Equal(50, result.Items.Count);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void A_page_alone_uses_25_rows()
    {
        var result = Paging.Page(Sixty, 2, null).Value!;

        Assert.Equal(Enumerable.Range(26, 25), result.Items);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Any_other_size_is_refused_as_invalid()
    {
        var result = Paging.Page(Sixty, 1, 10);

        Assert.False(result.IsSuccess);
        Assert.Equal(RefusalKind.Invalid, result.Refusal!.Kind);
        Assert.Equal("page-size", result.Refusal.Code);
    }
}
