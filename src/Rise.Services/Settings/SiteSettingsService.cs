using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.Email;
using Rise.Shared.Settings;

namespace Rise.Services.Settings;

/// <summary>
/// Reads and updates site-wide general settings such as the accommodation CIN.
/// </summary>
public class SiteSettingsService(
    ApplicationDbContext dbContext,
    IOptions<EmailOptions>? emailOptions = null)
    : ISiteSettingsService, ISiteSettingsAdminService
{
    public async Task<Result<SiteSettingsDto>> GetAsync(CancellationToken ctx = default)
    {
        var settings = await dbContext.GeneralSettings
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == GeneralSettings.SingletonId, ctx);

        return Result.Success(new SiteSettingsDto
        {
            Cin = settings?.Cin ?? GeneralSettings.DefaultCin,
            ContactEmail = GetConfiguredContactEmail(),
        });
    }

    public async Task<Result<SiteSettingsDto>> UpdateCinAsync(
        SiteSettingsRequest.UpdateCin request,
        CancellationToken ctx = default)
    {
        var settings = await dbContext.GeneralSettings
            .SingleOrDefaultAsync(item => item.Id == GeneralSettings.SingletonId, ctx);

        if (settings is null)
        {
            settings = new GeneralSettings(false, 0m);
            dbContext.GeneralSettings.Add(settings);
        }

        settings.UpdateCin(request.Cin);
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Site CIN updated to {Cin}", settings.Cin);

        return Result.Success(new SiteSettingsDto
        {
            Cin = settings.Cin,
            ContactEmail = GetConfiguredContactEmail(),
        });
    }

    private string? GetConfiguredContactEmail()
    {
        var configured = emailOptions?.Value.AdminNotificationEmail?.Trim();
        return string.IsNullOrWhiteSpace(configured) ? null : configured;
    }
}
