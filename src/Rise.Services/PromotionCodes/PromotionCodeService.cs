using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rise.Domain.Promotions;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.Identity;
using Rise.Services.Pricing;
using Rise.Shared.Common;
using Rise.Shared.Identity;
using Rise.Shared.PromotionCodes;

namespace Rise.Services.PromotionCodes;

public class PromotionCodeService(
    ApplicationDbContext dbContext,
    ISessionContextProvider? sessionContextProvider = null) : IPromotionCodeService
{
    public async Task<Result<PromotionCodeResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        var promotionCodes = await dbContext.PromotionCodes
            .AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Select(x => new PromotionCodeDto.Index
            {
                Id = x.Id,
                Code = x.Code,
                DiscountType = x.DiscountType == PromotionDiscountType.Percentage
                    ? PromotionCodeDiscountType.Percentage
                    : PromotionCodeDiscountType.Fixed,
                Value = x.Value,
                ValidFrom = x.ValidFrom,
                ValidTo = x.ValidTo,
                EmailRestriction = x.EmailRestriction,
                AppliesTo = x.AppliesTo == PromotionAppliesTo.NonRefundable
                    ? PromotionCodeAppliesTo.NonRefundable
                    : PromotionCodeAppliesTo.AllRates,
                IsActive = x.IsActive,
            })
            .ToListAsync(ctx);

        return Result.Success(new PromotionCodeResponse.Index
        {
            PromotionCodes = promotionCodes,
        });
    }

    public async Task<Result<PromotionCodeResponse.Create>> CreateAsync(
        PromotionCodeRequest.Create request,
        CancellationToken ctx = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var exists = await dbContext.PromotionCodes
            .AnyAsync(x => !x.IsDeleted && x.Code == code, ctx);

        if (exists)
            return Result.Conflict($"A promotion code named '{code}' already exists.");

        var promotionCode = new PromotionCode(
            code,
            request.DiscountType switch
            {
                PromotionCodeDiscountType.Percentage => PromotionDiscountType.Percentage,
                PromotionCodeDiscountType.Fixed => PromotionDiscountType.Fixed,
                _ => throw new ArgumentOutOfRangeException(nameof(request.DiscountType)),
            },
            request.Value,
            request.ValidFrom!.Value,
            request.ValidTo!.Value,
            request.EmailRestriction,
            request.AppliesTo switch
            {
                PromotionCodeAppliesTo.NonRefundable => PromotionAppliesTo.NonRefundable,
                PromotionCodeAppliesTo.AllRates => PromotionAppliesTo.AllRates,
                _ => throw new ArgumentOutOfRangeException(nameof(request.AppliesTo)),
            },
            request.IsActive);

        dbContext.PromotionCodes.Add(promotionCode);
        try
        {
            await dbContext.SaveChangesAsync(ctx);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            Log.Warning(exception, "Promotion code {PromotionCode} was created concurrently", code);
            return Result.Conflict($"A promotion code named '{code}' already exists.");
        }

        Log.Information("Promotion code {PromotionCodeId} created", promotionCode.Id);

        return Result.Success(new PromotionCodeResponse.Create
        {
            Id = promotionCode.Id,
            Code = promotionCode.Code,
        });
    }

    public async Task<Result> EditAsync(
        PromotionCodeRequest.Edit request,
        CancellationToken ctx = default)
    {
        var promotionCode = await dbContext.PromotionCodes
            .FirstOrDefaultAsync(x => x.Id == request.Id && !x.IsDeleted, ctx);

        if (promotionCode is null)
            return Result.NotFound($"Promotion code with ID '{request.Id}' was not found.");

        var code = request.Code.Trim().ToUpperInvariant();
        var exists = await dbContext.PromotionCodes
            .AnyAsync(x => !x.IsDeleted && x.Id != request.Id && x.Code == code, ctx);

        if (exists)
            return Result.Conflict($"A promotion code named '{code}' already exists.");

        promotionCode.Update(
            code,
            request.DiscountType switch
            {
                PromotionCodeDiscountType.Percentage => PromotionDiscountType.Percentage,
                PromotionCodeDiscountType.Fixed => PromotionDiscountType.Fixed,
                _ => throw new ArgumentOutOfRangeException(nameof(request.DiscountType)),
            },
            request.Value,
            request.ValidFrom!.Value,
            request.ValidTo!.Value,
            request.EmailRestriction,
            request.AppliesTo switch
            {
                PromotionCodeAppliesTo.NonRefundable => PromotionAppliesTo.NonRefundable,
                PromotionCodeAppliesTo.AllRates => PromotionAppliesTo.AllRates,
                _ => throw new ArgumentOutOfRangeException(nameof(request.AppliesTo)),
            },
            request.IsActive);

        try
        {
            await dbContext.SaveChangesAsync(ctx);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            Log.Warning(exception, "Promotion code {PromotionCode} was updated concurrently with duplicate code", code);
            return Result.Conflict($"A promotion code named '{code}' already exists.");
        }

        Log.Information("Promotion code {PromotionCodeId} updated", promotionCode.Id);
        return Result.Success();
    }

    public Task<Result> ActivateAsync(int id, CancellationToken ctx = default)
        => ChangeActiveAsync(id, true, ctx);

    public Task<Result> DeactivateAsync(int id, CancellationToken ctx = default)
        => ChangeActiveAsync(id, false, ctx);

    private async Task<Result> ChangeActiveAsync(int id, bool isActive, CancellationToken ctx)
    {
        var promotionCode = await dbContext.PromotionCodes
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted, ctx);

        if (promotionCode is null)
            return Result.NotFound($"Promotion code with ID '{id}' was not found.");

        if (isActive)
            promotionCode.Activate();
        else
            promotionCode.Deactivate();

        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Promotion code {PromotionCodeId} active status set to {IsActive}", promotionCode.Id, promotionCode.IsActive);

        return Result.Success();
    }

    public async Task<Result<PromotionCodeResponse.Validate>> ValidateAsync(
        PromotionCodeRequest.Validate request,
        CancellationToken ctx = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var promo = await dbContext.PromotionCodes
            .AsNoTracking()
            .FirstOrDefaultAsync(x => !x.IsDeleted && x.Code == code, ctx);

        if (promo is null)
            return Result.NotFound($"Promotion code '{request.Code}' was not found.");

        if (!promo.IsActive)
            return Result.Invalid(new ValidationError(nameof(request.Code), $"Promotion code '{promo.Code}' is not active."));

        var today = EstateClock.Today();
        if (today < promo.ValidFrom)
            return Result.Invalid(new ValidationError(nameof(request.Code), $"Promotion code '{promo.Code}' is not yet valid."));

        if (today > promo.ValidTo)
            return Result.Invalid(new ValidationError(nameof(request.Code), $"Promotion code '{promo.Code}' has expired."));

        if (!string.IsNullOrWhiteSpace(promo.EmailRestriction))
        {
            if (string.IsNullOrWhiteSpace(request.GuestEmail) ||
                !promo.EmailRestriction.Equals(request.GuestEmail.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return Result.Invalid(new ValidationError(nameof(request.Code), $"Promotion code '{promo.Code}' is not valid for this email address."));
            }
        }

        if (request.Rooms.Count == 0)
            return Result.Invalid(new ValidationError(nameof(request.Rooms), "Please select at least one room."));

        var hasPriceOverride = request.Rooms.Any(r => r.CustomNetPricePerNight.HasValue);
        if (hasPriceOverride && sessionContextProvider?.User?.IsInRole(AppRoles.Administrator) != true)
            return Result.Forbidden("Only administrators can override the calculated price.");

        if (request.Rooms.Any(r => r.CustomNetPricePerNight is <= 0m))
            return Result.Invalid(new ValidationError(nameof(request.Rooms), "The custom net price must be greater than zero."));

        var roomIds = request.Rooms.Select(r => r.RoomId).Distinct().ToList();
        var rooms = await dbContext.Rooms
            .Include(r => r.RoomType)
                .ThenInclude(rt => rt.Rates)
            .Where(r => !r.IsDeleted && roomIds.Contains(r.Id))
            .ToListAsync(ctx);

        var selections = new List<(Room Room, Rate Rate, decimal? CustomNetPricePerNight)>();
        foreach (var selection in request.Rooms)
        {
            var room = rooms.SingleOrDefault(r => r.Id == selection.RoomId);
            if (room is null)
                return Result.NotFound($"Room with ID '{selection.RoomId}' was not found.");

            var rate = room.RoomType.Rates.SingleOrDefault(r => r.Id == selection.RateId && !r.IsDeleted && r.IsActive);
            if (rate is null)
                return Result.Invalid(new ValidationError(nameof(request.Rooms), $"The selected rate is not available for room '{room.RoomType.Name}'."));

            selections.Add((room, rate, selection.CustomNetPricePerNight));
        }

        var nights = request.CheckOut.DayNumber - request.CheckIn.DayNumber;
        if (nights <= 0)
            nights = 1;

        var eligibleSelections = selections.Where(s =>
            promo.AppliesTo == PromotionAppliesTo.AllRates
            || (promo.AppliesTo == PromotionAppliesTo.NonRefundable && s.Rate.CancellationPolicy == CancellationPolicy.NonRefundable))
            .ToList();

        if (eligibleSelections.Count == 0)
        {
            return Result.Invalid(new ValidationError(nameof(request.Code),
                promo.AppliesTo == PromotionAppliesTo.NonRefundable
                    ? $"Promotion code '{promo.Code}' only applies to non-refundable rates."
                    : $"Promotion code '{promo.Code}' is not applicable to the selected rooms."));
        }

        var settings = await dbContext.GeneralSettings
            .AsNoTracking()
            .SingleAsync(item => item.Id == GeneralSettings.SingletonId, ctx);

        var eligibleAmountExclVat = eligibleSelections.Sum(s =>
            (s.CustomNetPricePerNight.HasValue
                ? PriceCalculator.RoundToCents(s.CustomNetPricePerNight.Value)
                : s.Rate.PricePerNight) * nights);
        var grossDiscount = PriceCalculator.CalculatePromotionDiscount(
            eligibleAmountExclVat,
            promo.DiscountType,
            promo.Value,
            settings.IsVatEnabled,
            settings.VatPercentage);

        return Result.Success(new PromotionCodeResponse.Validate
        {
            Code = promo.Code,
            DiscountAmount = grossDiscount,
        });
    }
}
