using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Shared.Common;
using Rise.Shared.Rates;
using Rise.Shared.Rooms;

namespace Rise.Services.Rates;

public sealed class RateService(ApplicationDbContext dbContext) : IRateService
{
    public async Task<Result<RateResponse.Create>> CreateAsync(
        RateRequest.Create request,
        CancellationToken cancellationToken = default)
    {
        // ! RoomName keeps its name for the api, it holds the name of the room type since the rates belong to the type
        var roomType = await dbContext.RoomTypes
            .FirstOrDefaultAsync(t => t.Name == request.RoomName && !t.IsDeleted, cancellationToken);

        if (roomType is null)
        {
            return Result.NotFound("Room type not found.");
        }

        var rate = roomType.AddRate(
            request.Name,
            request.PricePerNight,
            request.Description,
            request.StartDate,
            request.EndDate);

        rate.IsActive = request.IsActive;

        rate.MinNights = request.MinNights;

        // the english texts are the name and description above
        foreach (var language in Languages.Supported.Where(l => l != Languages.Default))
        {
            var texts = request.Translations.GetValueOrDefault(language);
            rate.SetTranslation(language, texts?.Name, texts?.Description);
        }

        // * a new rate is non refundable in the domain, a refundable one follows the policy picked in the form
        if (request.IsRefundable)
        {
            var refundPolicy = await dbContext.RefundPolicies
                .FirstOrDefaultAsync(p => p.Id == request.RefundPolicyId && !p.IsDeleted, cancellationToken);

            if (refundPolicy is null)
                return Result.NotFound("Refund policy not found.");

            rate.MakeRefundable(refundPolicy);
        }

        if (request.IncludedServiceIds?.Any() == true)
        {
            var services = await dbContext.ExtraServices
                .Where(s => request.IncludedServiceIds.Contains(s.Id) && !s.IsDeleted)
                .ToListAsync(cancellationToken);
            rate.SetIncludedServices(services);
        }

        dbContext.Rates.Add(rate);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(new RateResponse.Create
        {
            Id = rate.Id,
            Name = rate.Name,
        });
    }

    public async Task<Result<RateResponse.Index>> GetIndexAsync(
        RateRequest.Index request,
        CancellationToken ctx = default)
    {

        var query = dbContext.Rates
            .Where(rate => !rate.IsDeleted && !rate.RoomType.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var searchTerm = request.SearchTerm.Trim();
            query = query.Where(rate =>
                rate.Name.Contains(searchTerm) ||
                rate.RoomType.Name.Contains(searchTerm));
        }

        if (!string.IsNullOrWhiteSpace(request.RoomName))
            query = query.Where(rate => rate.RoomType.Name == request.RoomName);

        // * filter on the real cancellation policy, not on the description text
        if (request.Policy == RatePolicies.Refundable)
            query = query.Where(rate => rate.CancellationPolicy == CancellationPolicy.Refundable);
        else if (request.Policy == RatePolicies.NonRefundable)
            query = query.Where(rate => rate.CancellationPolicy == CancellationPolicy.NonRefundable);

        if (request.FilterByDateRange)
        {
            query = query.Where(rate =>
                rate.StartDate == request.StartDate &&
                rate.EndDate == request.EndDate);
        }
        else
        {
            if (request.StartDate is not null)
                query = query.Where(rate => rate.StartDate == request.StartDate);

            if (request.EndDate is not null)
                query = query.Where(rate => rate.EndDate == request.EndDate);
        }

        var totalCount = await query.CountAsync(ctx);

        query = request.OrderBy switch
        {
            "Name" => request.OrderDescending
                ? query.OrderByDescending(rate => rate.Name)
                : query.OrderBy(rate => rate.Name),
            "RoomName" => request.OrderDescending
                ? query.OrderByDescending(rate => rate.RoomType.Name)
                : query.OrderBy(rate => rate.RoomType.Name),
            "PricePerNight" => request.OrderDescending
                ? query.OrderByDescending(rate => rate.PricePerNight)
                : query.OrderBy(rate => rate.PricePerNight),
            "StartDate" => request.OrderDescending
                ? query.OrderByDescending(rate => rate.StartDate)
                : query.OrderBy(rate => rate.StartDate),
            "EndDate" => request.OrderDescending
                ? query.OrderByDescending(rate => rate.EndDate)
                : query.OrderBy(rate => rate.EndDate),
            _ => query.OrderByDescending(rate => rate.Id),
        };

        var allNonDeletedRates = dbContext.Rates
            .Where(rate => !rate.IsDeleted && !rate.RoomType.IsDeleted);

        var roomNames = await allNonDeletedRates
            .Select(rate => rate.RoomType.Name)
            .Distinct()
            .OrderBy(name => name)
            .ToListAsync(ctx);

        // only the policies that exist, as the texts the page sends back in the filter
        var usedPolicies = await allNonDeletedRates
            .Select(rate => rate.CancellationPolicy)
            .Distinct()
            .ToListAsync(ctx);
        var policies = usedPolicies
            .Select(policy => policy == CancellationPolicy.Refundable ? RatePolicies.Refundable : RatePolicies.NonRefundable)
            .OrderBy(policy => policy)
            .ToList();

        var dateRanges = await allNonDeletedRates
            .Select(rate => new { rate.StartDate, rate.EndDate })
            .Distinct()
            .ToListAsync(ctx);
        var dateRangeOptions = dateRanges
            .Where(period => period.StartDate is not null || period.EndDate is not null)
            .Select(period =>
                $"{period.StartDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? ""} - " +
                $"{period.EndDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? ""}")
            .OrderBy(period => period)
            .ToList();

        var rows = await query
            .AsNoTracking()
            .Skip(request.Skip)
            .Take(request.Take)
            .Select(rate => new
            {
                Dto = new RateDto.Index
                {
                    Id = rate.Id,
                    Name = rate.Name,
                    RoomName = rate.RoomType.Name,
                    PricePerNight = rate.PricePerNight,
                    IsActive = rate.IsActive,
                    Description = rate.Description,
                    // what the edit form needs, same mapping as RoomService
                    MinNights = rate.MinNights,
                    IsRefundable = rate.CancellationPolicy == CancellationPolicy.Refundable,
                    RefundPolicyId = (object?)rate.RefundPolicy == null ? null : rate.RefundPolicy.Id,
                    RefundPolicyName = (object?)rate.RefundPolicy == null ? null : rate.RefundPolicy.Name,
                    FullRefundDays = (object?)rate.RefundPolicy == null ? 0 : rate.RefundPolicy.FullRefundDays,
                    PartialRefundDays = (object?)rate.RefundPolicy == null ? 0 : rate.RefundPolicy.PartialRefundDays,
                    PartialRefundPercent = (object?)rate.RefundPolicy == null ? 0 : rate.RefundPolicy.PartialRefundPercent,
                    StartDate = rate.StartDate,
                    EndDate = rate.EndDate,
                    IncludedServices = rate.IncludedServices
                    .Where(s => !s.IsDeleted)
                    .Select(s => new RateDto.IncludedService
                    {
                        Id = s.Id,
                        Name = s.Name,
                        Price = s.Price
                    }).ToList()
                },
                // ! entity framework cant build a dictionary in the query, so the rows are read here and mapped below
                Translations = rate.Translations.Select(t => new { t.Language, t.Name, t.Description }).ToList(),
            })
            .ToListAsync(ctx);

        var rates = rows.Select(row =>
        {
            row.Dto.Translations = row.Translations.ToDictionary(t => t.Language, t => new RateDto.Texts { Name = t.Name, Description = t.Description });
            return row.Dto;
        }).ToList();

        return Result.Success(new RateResponse.Index
        {
            Rates = rates,
            RoomNames = roomNames,
            Policies = policies,
            DateRanges = dateRangeOptions,
            TotalCount = totalCount,
        });
    }
}
