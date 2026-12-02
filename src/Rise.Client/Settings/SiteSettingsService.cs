using Rise.Client.Common;
using Rise.Shared.Settings;

namespace Rise.Client.Settings;

/// <summary>
/// Client implementation of <see cref="ISiteSettingsService"/> for public guest pages.
/// </summary>
public class SiteSettingsService(HttpClient httpClient) : ISiteSettingsService
{
    public async Task<Result<SiteSettingsDto>> GetAsync(CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync("/api/settings/site", ctx);
        return await ResultReader.ReadAsync<SiteSettingsDto>(response, ctx);
    }
}
