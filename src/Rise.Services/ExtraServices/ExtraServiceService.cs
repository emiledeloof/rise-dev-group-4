using Microsoft.EntityFrameworkCore;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.Pricing;
using Rise.Shared.ExtraServices;
using SharedCadence = Rise.Shared.ExtraServices.ChargeCadence;

namespace Rise.Services.ExtraServices;

/// <summary>
/// Reads the extra services a guest can add to a booking.
/// </summary>
public class ExtraServiceService(ApplicationDbContext dbContext) : IExtraServiceService
{
    public async Task<Result<ExtraServiceResponse.Index>> GetAvailableAsync(CancellationToken ctx = default)
    {
        var settings = await dbContext.GeneralSettings
            .AsNoTracking()
            .SingleAsync(x => x.Id == GeneralSettings.SingletonId, ctx);

        var services = await dbContext.ExtraServices
            .AsNoTracking()
            .Where(s => !s.IsDeleted && s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new ExtraServiceDto.Index
            {
                Id = s.Id,
                Name = s.Name,
                Description = s.Description,
                Price = s.Price,
                Cadence = (SharedCadence)s.Cadence,
                IsPerPerson = s.IsPerPerson,
                IsActive = s.IsActive
            })
            .ToListAsync(ctx);

        // the admin enters the price without VAT like the rates, the guest sees what they pay
        foreach (var service in services)
            service.Price = PriceCalculator.InclusiveOfVat(service.Price, settings.IsVatEnabled, settings.VatPercentage);

        return Result.Success(new ExtraServiceResponse.Index { Services = services });
    }
}
