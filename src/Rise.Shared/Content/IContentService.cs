using Rise.Shared.Common;

namespace Rise.Shared.Content;

public interface IContentService
{
    Task<Result<ContentResponse.Pages>> GetPagesAsync(CancellationToken ctx = default);

    Task<Result<ContentDto.PageContent>> GetPageAsync(
        string pageKey,
        string? language = Languages.Default,
        CancellationToken ctx = default);

    Task<Result<ContentDto.PageContent>> UpdatePageAsync(
        ContentRequest.UpdatePage request,
        CancellationToken ctx = default);

    Task<Result<ContentDto.PageContent>> ResetPageAsync(
        ContentRequest.ResetPage request,
        CancellationToken ctx = default);
}
