using Rise.Shared.Settings;

namespace Rise.Server.Endpoints.Settings;

/// <summary>
/// Public endpoint returning general site settings (such as the CIN) for the guest footer.
/// </summary>
public class GetSiteSettings(ISiteSettingsService siteSettingsService)
    : EndpointWithoutRequest<Result<SiteSettingsDto>>
{
    public override void Configure()
    {
        Get("/api/settings/site");
        AllowAnonymous();
    }

    public override Task<Result<SiteSettingsDto>> ExecuteAsync(CancellationToken ct)
        => siteSettingsService.GetAsync(ct);
}
