using Ardalis.Result;
using Rise.Shared.Common;
using Rise.Shared.Content;

namespace Rise.Client.Tests.Content;

public class FakeContentService : IContentService
{
    public List<ContentDto.PageSummary> Pages { get; } =
    [
        new() { PageKey = "home", Title = "Home", PublicRoute = "/", IsLocalized = true },
        new() { PageKey = "estate", Title = "Estate", PublicRoute = "/estate", IsLocalized = true },
        new() { PageKey = "legal", Title = "Legal", PublicRoute = "/privacy", IsLocalized = false },
    ];

    // true to answer the list of pages with an error
    public bool FailPages { get; set; }

    public Task<Result<ContentResponse.Pages>> GetPagesAsync(CancellationToken ctx = default)
        => Task.FromResult(FailPages
            ? Result<ContentResponse.Pages>.Error()
            : Result.Success(new ContentResponse.Pages { Items = Pages }));

    public Task<Result<ContentDto.PageContent>> GetPageAsync(
        string pageKey,
        string? language = Languages.Default,
        CancellationToken ctx = default)
    {
        var page = Pages.FirstOrDefault(p => p.PageKey == pageKey);
        if (page is null)
            return Task.FromResult(Result<ContentDto.PageContent>.NotFound());

        return Task.FromResult(Result.Success(new ContentDto.PageContent
        {
            PageKey = page.PageKey,
            Title = page.Title,
            PublicRoute = page.PublicRoute,
            Language = language ?? Languages.Default,
            Entries = [],
        }));
    }

    public Task<Result<ContentDto.PageContent>> UpdatePageAsync(
        ContentRequest.UpdatePage request,
        CancellationToken ctx = default)
        => GetPageAsync(request.PageKey, request.Language, ctx);

    public Task<Result<ContentDto.PageContent>> ResetPageAsync(
        ContentRequest.ResetPage request,
        CancellationToken ctx = default)
        => GetPageAsync(request.PageKey, request.Language, ctx);
}
