namespace Rise.Shared.Settings;

/// <summary>
/// Public read contract for general site settings shown to guests.
/// </summary>
public interface ISiteSettingsService
{
    Task<Result<SiteSettingsDto>> GetAsync(CancellationToken ctx = default);
}
