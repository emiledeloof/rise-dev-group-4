using System.Net.Http.Json;
using Rise.Client.Common;
using Rise.Shared.Settings;

namespace Rise.Client.Settings;

/// <summary>
/// Client implementation of <see cref="ISiteSettingsAdminService"/> for admin settings management.
/// </summary>
public class SiteSettingsAdminService(HttpClient httpClient) : ISiteSettingsAdminService
{
    public async Task<Result<SiteSettingsDto>> GetAsync(CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync("/api/settings/site", ctx);
        return await ResultReader.ReadAsync<SiteSettingsDto>(response, ctx);
    }

    public async Task<Result<SiteSettingsDto>> UpdateCinAsync(
        SiteSettingsRequest.UpdateCin request,
        CancellationToken ctx = default)
    {
        var response = await httpClient.PutAsJsonAsync("/api/settings/cin", request, ctx);
        return await ResultReader.ReadAsync<SiteSettingsDto>(response, ctx);
    }
}
