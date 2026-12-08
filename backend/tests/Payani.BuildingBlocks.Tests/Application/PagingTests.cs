using Payani.BuildingBlocks.Application.Paging;

namespace Payani.BuildingBlocks.Tests.Application;

public sealed class PagingTests
{
    [Theory]
    [InlineData(0, 0, 1, 20)]
    [InlineData(3, 500, 3, 100)]
    [InlineData(2, 10, 2, 10)]
    public void Page_request_is_clamped(int page, int size, int expectedPage, int expectedSize)
    {
        var request = new PageRequest(page, size);

        request.Page.ShouldBe(expectedPage);
        request.PageSize.ShouldBe(expectedSize);
    }

    [Fact]
    public void Paged_result_computes_pages()
    {
        var result = new PagedResult<string>(["a", "b"], Page: 2, PageSize: 2, TotalCount: 5);

        result.TotalPages.ShouldBe(3);
        result.HasNextPage.ShouldBeTrue();
        result.HasPreviousPage.ShouldBeTrue();
        new PageRequest(3, 10).Skip.ShouldBe(20);
    }
}
