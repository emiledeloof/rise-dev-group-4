using Rise.Shared.Content;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Content;

/// <summary>
/// Resets page entries for a specific language back to default values, admin only.
/// </summary>
public class ResetPage(IContentService contentService)
    : Endpoint<ContentRequest.ResetPage, Result<ContentDto.PageContent>>
{
    public override void Configure()
    {
        Post("/api/content/{pageKey}/reset");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<ContentDto.PageContent>> ExecuteAsync(ContentRequest.ResetPage req, CancellationToken ct)
    {
        req.PageKey = Route<string>("pageKey") ?? req.PageKey;
        return contentService.ResetPageAsync(req, ct);
    }
}
