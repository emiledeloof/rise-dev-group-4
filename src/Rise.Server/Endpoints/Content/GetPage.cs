using Rise.Shared.Content;

namespace Rise.Server.Endpoints.Content;

/// <summary>
/// Public endpoint returning localized page content with automatic fallback to English/defaults.
/// </summary>
public class GetPage(IContentService contentService) : EndpointWithoutRequest<Result<ContentDto.PageContent>>
{
    public override void Configure()
    {
        Get("/api/content/{pageKey}");
        AllowAnonymous();
    }

    public override Task<Result<ContentDto.PageContent>> ExecuteAsync(CancellationToken ct)
    {
        var pageKey = Route<string>("pageKey") ?? string.Empty;
        var language = Query<string?>("language", isRequired: false);
        return contentService.GetPageAsync(pageKey, language, ct);
    }
}
