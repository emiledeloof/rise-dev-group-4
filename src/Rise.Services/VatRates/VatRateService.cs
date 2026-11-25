using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Shared.VatRates;

namespace Rise.Services.VatRates;

/// <summary>
/// create, read, update and delete of the VAT rates for the admin settings page
/// the bill lines and booked rooms keep their own copy of the pct, so nothing here changes an existing bill
/// </summary>
public class VatRateService(ApplicationDbContext dbContext) : IVatRateService
{
    public async Task<Result<VatRateResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        var rates = await dbContext.VatRates
            .AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderByDescending(x => x.Percentage)
            .Select(x => new VatRateDto.Index
            {
                Id = x.Id,
                Name = x.Name,
                Percentage = x.Percentage,
            })
            .ToListAsync(ctx);

        return Result.Success(new VatRateResponse.Index { VatRates = rates });
    }

    public async Task<Result<VatRateResponse.Create>> CreateAsync(VatRateRequest.Create request, CancellationToken ctx = default)
    {
        if (await PercentageIsTakenAsync(request.Percentage, null, ctx))
            return DuplicateConflict(request.Percentage);

        var rate = new VatRate(request.Name, request.Percentage);
        dbContext.VatRates.Add(rate);
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("VAT rate {VatRateId} of {Percentage}% created", rate.Id, rate.Percentage);

        return Result.Success(new VatRateResponse.Create { Id = rate.Id });
    }

    /// <summary>
    /// the global setting and the extra services that use the old pct move to the new one in the same save,
    /// so they never point to a pct that is not managed anymore
    /// </summary>
    public async Task<Result> EditAsync(VatRateRequest.Edit request, CancellationToken ctx = default)
    {
        var rate = await dbContext.VatRates
            .FirstOrDefaultAsync(x => x.Id == request.VatRateId && !x.IsDeleted, ctx);

        if (rate is null)
            return Result.NotFound($"VAT rate with id '{request.VatRateId}' was not found.");

        if (await PercentageIsTakenAsync(request.Percentage, rate.Id, ctx))
            return DuplicateConflict(request.Percentage);

        var oldPercentage = rate.Percentage;
        rate.Update(request.Name, request.Percentage);

        if (oldPercentage != rate.Percentage)
        {
            var settings = await dbContext.GeneralSettings
                .SingleAsync(x => x.Id == GeneralSettings.SingletonId, ctx);
            if (settings.VatPercentage == oldPercentage)
                settings.Update(settings.IsVatEnabled, rate.Percentage);

            var extras = await dbContext.ExtraServices
                .Where(x => !x.IsDeleted && x.VatPercentage == oldPercentage)
                .ToListAsync(ctx);
            foreach (var extra in extras)
                extra.VatPercentage = rate.Percentage;
        }

        await dbContext.SaveChangesAsync(ctx);

        Log.Information("VAT rate {VatRateId} changed from {OldPercentage}% to {Percentage}%", rate.Id, oldPercentage, rate.Percentage);

        return Result.Success();
    }

    public async Task<Result> DeleteAsync(int vatRateId, CancellationToken ctx = default)
    {
        var rate = await dbContext.VatRates
            .FirstOrDefaultAsync(x => x.Id == vatRateId && !x.IsDeleted, ctx);

        if (rate is null)
            return Result.NotFound($"VAT rate with id '{vatRateId}' was not found.");

        var usedBy = new List<string>();

        var settingsUseIt = await dbContext.GeneralSettings
            .AnyAsync(x => x.Id == GeneralSettings.SingletonId && x.VatPercentage == rate.Percentage, ctx);
        if (settingsUseIt)
            usedBy.Add("the general VAT setting of the rooms");

        var extraNames = await dbContext.ExtraServices
            .Where(x => !x.IsDeleted && x.VatPercentage == rate.Percentage)
            .OrderBy(x => x.Name)
            .Select(x => x.Name)
            .ToListAsync(ctx);
        usedBy.AddRange(extraNames);

        if (usedBy.Count > 0)
        {
            return Result.Conflict(
                $"The VAT rate of {Percent(rate.Percentage)} is still used by {string.Join(", ", usedBy)}. Pick an other rate there first.");
        }

        // the EntityBeforeSaveTrigger turns the remove into IsDeleted
        dbContext.VatRates.Remove(rate);
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("VAT rate {VatRateId} of {Percentage}% deleted", rate.Id, rate.Percentage);

        return Result.Success();
    }

    private Task<bool> PercentageIsTakenAsync(decimal percentage, int? ignoredId, CancellationToken ctx)
        => dbContext.VatRates.AnyAsync(x => !x.IsDeleted && x.Id != ignoredId && x.Percentage == percentage, ctx);

    private static Result DuplicateConflict(decimal percentage)
        => Result.Conflict($"A VAT rate of {Percent(percentage)} already exists.");

    // eg 22 % or 5.5 %, the same as the admin pages show it
    private static string Percent(decimal percentage)
        => $"{percentage.ToString("0.##", CultureInfo.InvariantCulture)} %";
}
