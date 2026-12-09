using Rise.Shared.Content;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Content;

/// <summary>
/// Machine translates the saved texts of a page into the other languages, admin only.
/// </summary>
public class TranslatePage(IContentService contentService)
    : Endpoint<ContentRequest.Translate, Result<IEnumerable<string>>>
{
    public override void Configure()
    {
        Post("/api/content/{pageKey}/translate");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<IEnumerable<string>>> ExecuteAsync(ContentRequest.Translate req, CancellationToken ct)
    {
        req.PageKey = Route<string>("pageKey") ?? req.PageKey;
        return contentService.TranslatePageAsync(req, ct);
    }
}
