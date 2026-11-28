using Rise.Shared.Content;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Content;

/// <summary>
/// Updates editable page entries for a specific language, admin only.
/// </summary>
public class UpdatePage(IContentService contentService)
    : Endpoint<ContentRequest.UpdatePage, Result<ContentDto.PageContent>>
{
    public override void Configure()
    {
        Put("/api/content/{pageKey}");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<ContentDto.PageContent>> ExecuteAsync(ContentRequest.UpdatePage req, CancellationToken ct)
    {
        req.PageKey = Route<string>("pageKey") ?? req.PageKey;
        return contentService.UpdatePageAsync(req, ct);
    }
}
