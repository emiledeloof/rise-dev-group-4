using Microsoft.EntityFrameworkCore;
using Rise.Persistence;
using Rise.Shared.ExtraServices;
using SharedCadence = Rise.Shared.ExtraServices.ChargeCadence;

namespace Rise.Services.ExtraServices;

/// <summary>
/// Reads the extra services of the catalogue.
/// </summary>
public class ExtraServiceService(ApplicationDbContext dbContext) : IExtraServiceService
{
    public async Task<Result<ExtraServiceResponse.Index>> GetIndexAsync(bool onlyActive = false, CancellationToken ctx = default)
    {
        var query = dbContext.ExtraServices
            .AsNoTracking()
            .Where(s => !s.IsDeleted);

        if (onlyActive)
        {
            query = query.Where(s => s.IsActive);
        }

        var services = await query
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

        return Result.Success(new ExtraServiceResponse.Index { Services = services });
    }
}
