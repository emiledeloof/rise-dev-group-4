using Rise.Shared.Identity;
using Rise.Shared.Settings;

namespace Rise.Server.Endpoints.Settings;

/// <summary>
/// Admin endpoint to update the accommodation CIN code.
/// </summary>
public class UpdateCin(ISiteSettingsAdminService siteSettingsAdminService)
    : Endpoint<SiteSettingsRequest.UpdateCin, Result<SiteSettingsDto>>
{
    public override void Configure()
    {
        Put("/api/settings/cin");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<SiteSettingsDto>> ExecuteAsync(
        SiteSettingsRequest.UpdateCin request,
        CancellationToken ct)
        => siteSettingsAdminService.UpdateCinAsync(request, ct);
}
