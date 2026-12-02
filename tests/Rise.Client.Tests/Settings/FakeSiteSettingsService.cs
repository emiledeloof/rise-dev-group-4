using Ardalis.Result;
using Rise.Shared.Settings;

namespace Rise.Client.Settings;

/// <summary>
/// In-memory <see cref="ISiteSettingsService"/> and <see cref="ISiteSettingsAdminService"/> for bUnit tests.
/// </summary>
public class FakeSiteSettingsService : ISiteSettingsService, ISiteSettingsAdminService
{
    public string Cin { get; set; } = "IT090036C2000U5607";
    public string? ContactEmail { get; set; }

    public Result<SiteSettingsDto>? GetAnswer { get; set; }
    public Result<SiteSettingsDto>? UpdateAnswer { get; set; }
    public SiteSettingsRequest.UpdateCin? LastUpdate { get; private set; }

    public Task<Result<SiteSettingsDto>> GetAsync(CancellationToken ctx = default)
        => Task.FromResult(GetAnswer ?? Result.Success(new SiteSettingsDto { Cin = Cin, ContactEmail = ContactEmail }));

    public Task<Result<SiteSettingsDto>> UpdateCinAsync(
        SiteSettingsRequest.UpdateCin request,
        CancellationToken ctx = default)
    {
        LastUpdate = new SiteSettingsRequest.UpdateCin { Cin = request.Cin };
        if (UpdateAnswer is not null)
            return Task.FromResult(UpdateAnswer);

        Cin = request.Cin.Trim();
        return Task.FromResult(Result.Success(new SiteSettingsDto { Cin = Cin, ContactEmail = ContactEmail }));
    }
}
