using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rise.Domain.Promotions;
using Rise.Persistence;
using Rise.Shared.PromotionCodes;

namespace Rise.Services.PromotionCodes;

public class PromotionCodeService(ApplicationDbContext dbContext) : IPromotionCodeService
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
            })
        {
            IsActive = request.IsActive,
        };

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
}
