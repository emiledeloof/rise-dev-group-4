using Rise.Shared.Content;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Content;

/// <summary>
/// Lists all editable CMS pages for the admin Content Manager tabs.
/// </summary>
public class Pages(IContentService contentService) : EndpointWithoutRequest<Result<ContentResponse.Pages>>
{
    public override void Configure()
    {
        Get("/api/content");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<ContentResponse.Pages>> ExecuteAsync(CancellationToken ct)
        => contentService.GetPagesAsync(ct);
}
