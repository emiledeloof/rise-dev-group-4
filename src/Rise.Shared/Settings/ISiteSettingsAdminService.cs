namespace Rise.Shared.Settings;

/// <summary>
/// Admin contract for reading and updating general site settings such as the CIN.
/// </summary>
public interface ISiteSettingsAdminService
{
    Task<Result<SiteSettingsDto>> GetAsync(CancellationToken ctx = default);
    Task<Result<SiteSettingsDto>> UpdateCinAsync(SiteSettingsRequest.UpdateCin request, CancellationToken ctx = default);
}
