using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Promotions;
using Rise.Persistence;
using Rise.Services.PromotionCodes;
using Rise.Shared.PromotionCodes;
using Shouldly;
using Xunit;

namespace Rise.Services.Tests.Promotions;

public class PromotionCodeServiceShould
{
    private static ApplicationDbContext NewDbContext(string name)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task ReturnEmptyListWhenNoPromotionCodesExist()
    {
        await using var dbContext = NewDbContext(nameof(ReturnEmptyListWhenNoPromotionCodesExist));
        var service = new PromotionCodeService(dbContext);

        var result = await service.GetIndexAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.PromotionCodes.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReturnActiveAndInactivePromotionCodesExcludingDeleted()
    {
        await using var dbContext = NewDbContext(nameof(ReturnActiveAndInactivePromotionCodesExcludingDeleted));

        var promo1 = new PromotionCode(
            "SUMMER26",
            PromotionDiscountType.Percentage,
            15m,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 8, 31),
            null,
            PromotionAppliesTo.AllRates)
        {
            IsActive = true,
            CreatedAt = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc)
        };

        var promo2 = new PromotionCode(
            "WINTER26",
            PromotionDiscountType.Fixed,
            50m,
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 31),
            "vip@example.com",
            PromotionAppliesTo.NonRefundable)
        {
            IsActive = false,
            CreatedAt = new DateTime(2026, 2, 1, 10, 0, 0, DateTimeKind.Utc)
        };

        var deletedPromo = new PromotionCode(
            "DELETED",
            PromotionDiscountType.Percentage,
            10m,
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 1, 31),
            null,
            PromotionAppliesTo.AllRates)
        {
            IsDeleted = true,
            CreatedAt = new DateTime(2026, 3, 1, 10, 0, 0, DateTimeKind.Utc)
        };

        dbContext.PromotionCodes.AddRange(promo1, promo2, deletedPromo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var result = await service.GetIndexAsync();

        result.IsSuccess.ShouldBeTrue();
        var list = result.Value.PromotionCodes.ToList();
        list.Count.ShouldBe(2);

        list[0].Code.ShouldBe("WINTER26");
        list[0].DiscountType.ShouldBe(PromotionCodeDiscountType.Fixed);
        list[0].Value.ShouldBe(50m);
        list[0].EmailRestriction.ShouldBe("vip@example.com");
        list[0].AppliesTo.ShouldBe(PromotionCodeAppliesTo.NonRefundable);
        list[0].IsActive.ShouldBeFalse();

        list[1].Code.ShouldBe("SUMMER26");
        list[1].DiscountType.ShouldBe(PromotionCodeDiscountType.Percentage);
        list[1].Value.ShouldBe(15m);
        list[1].EmailRestriction.ShouldBeNull();
        list[1].AppliesTo.ShouldBe(PromotionCodeAppliesTo.AllRates);
        list[1].IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task EditExistingPromotionCodeSuccessfully()
    {
        await using var dbContext = NewDbContext(nameof(EditExistingPromotionCodeSuccessfully));
        var promo = new PromotionCode(
            "ORIGINAL",
            PromotionDiscountType.Percentage,
            10m,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 8, 31),
            null,
            PromotionAppliesTo.AllRates);
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var result = await service.EditAsync(new PromotionCodeRequest.Edit
        {
            Id = promo.Id,
            Code = "UPDATED",
            DiscountType = PromotionCodeDiscountType.Fixed,
            Value = 25m,
            ValidFrom = new DateOnly(2026, 7, 1),
            ValidTo = new DateOnly(2026, 9, 30),
            EmailRestriction = "test@example.com",
            AppliesTo = PromotionCodeAppliesTo.NonRefundable,
            IsActive = false
        });

        result.IsSuccess.ShouldBeTrue();

        var updated = await dbContext.PromotionCodes.FindAsync(promo.Id);
        updated.ShouldNotBeNull();
        updated.Code.ShouldBe("UPDATED");
        updated.DiscountType.ShouldBe(PromotionDiscountType.Fixed);
        updated.Value.ShouldBe(25m);
        updated.ValidFrom.ShouldBe(new DateOnly(2026, 7, 1));
        updated.ValidTo.ShouldBe(new DateOnly(2026, 9, 30));
        updated.EmailRestriction.ShouldBe("test@example.com");
        updated.AppliesTo.ShouldBe(PromotionAppliesTo.NonRefundable);
        updated.IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task ReturnNotFoundWhenEditingNonExistentPromotionCode()
    {
        await using var dbContext = NewDbContext(nameof(ReturnNotFoundWhenEditingNonExistentPromotionCode));
        var service = new PromotionCodeService(dbContext);

        var result = await service.EditAsync(new PromotionCodeRequest.Edit
        {
            Id = 999,
            Code = "NONEXISTENT",
            DiscountType = PromotionCodeDiscountType.Percentage,
            Value = 10m,
            ValidFrom = new DateOnly(2026, 6, 1),
            ValidTo = new DateOnly(2026, 8, 31),
            AppliesTo = PromotionCodeAppliesTo.AllRates,
            IsActive = true
        });

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnConflictWhenEditingWithCodeAlreadyUsedByAnotherPromotionCode()
    {
        await using var dbContext = NewDbContext(nameof(ReturnConflictWhenEditingWithCodeAlreadyUsedByAnotherPromotionCode));
        var promo1 = new PromotionCode("PROMO1", PromotionDiscountType.Percentage, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, PromotionAppliesTo.AllRates);
        var promo2 = new PromotionCode("PROMO2", PromotionDiscountType.Percentage, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, PromotionAppliesTo.AllRates);
        dbContext.PromotionCodes.AddRange(promo1, promo2);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var result = await service.EditAsync(new PromotionCodeRequest.Edit
        {
            Id = promo2.Id,
            Code = "PROMO1",
            DiscountType = PromotionCodeDiscountType.Percentage,
            Value = 10m,
            ValidFrom = new DateOnly(2026, 1, 1),
            ValidTo = new DateOnly(2026, 1, 31),
            AppliesTo = PromotionCodeAppliesTo.AllRates,
            IsActive = true
        });

        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task AllowEditingWithSameCodeForSameEntity()
    {
        await using var dbContext = NewDbContext(nameof(AllowEditingWithSameCodeForSameEntity));
        var promo = new PromotionCode("PROMO1", PromotionDiscountType.Percentage, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, PromotionAppliesTo.AllRates);
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var result = await service.EditAsync(new PromotionCodeRequest.Edit
        {
            Id = promo.Id,
            Code = "PROMO1",
            DiscountType = PromotionCodeDiscountType.Percentage,
            Value = 15m,
            ValidFrom = new DateOnly(2026, 1, 1),
            ValidTo = new DateOnly(2026, 1, 31),
            AppliesTo = PromotionCodeAppliesTo.AllRates,
            IsActive = true
        });

        result.IsSuccess.ShouldBeTrue();
        var updated = await dbContext.PromotionCodes.FindAsync(promo.Id);
        updated!.Value.ShouldBe(15m);
    }

    [Fact]
    public async Task ActivateExistingPromotionCode()
    {
        await using var dbContext = NewDbContext(nameof(ActivateExistingPromotionCode));
        var promo = new PromotionCode("PROMO1", PromotionDiscountType.Percentage, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, PromotionAppliesTo.AllRates)
        {
            IsActive = false
        };
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var result = await service.ActivateAsync(promo.Id);

        result.IsSuccess.ShouldBeTrue();
        var updated = await dbContext.PromotionCodes.FindAsync(promo.Id);
        updated!.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task DeactivateExistingPromotionCode()
    {
        await using var dbContext = NewDbContext(nameof(DeactivateExistingPromotionCode));
        var promo = new PromotionCode("PROMO1", PromotionDiscountType.Percentage, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, PromotionAppliesTo.AllRates)
        {
            IsActive = true
        };
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var result = await service.DeactivateAsync(promo.Id);

        result.IsSuccess.ShouldBeTrue();
        var updated = await dbContext.PromotionCodes.FindAsync(promo.Id);
        updated!.IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task ReturnNotFoundWhenActivatingNonExistentOrDeletedPromotionCode()
    {
        await using var dbContext = NewDbContext(nameof(ReturnNotFoundWhenActivatingNonExistentOrDeletedPromotionCode));
        var deletedPromo = new PromotionCode("DELETED", PromotionDiscountType.Percentage, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, PromotionAppliesTo.AllRates)
        {
            IsDeleted = true,
            IsActive = false
        };
        dbContext.PromotionCodes.Add(deletedPromo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var notFoundResult = await service.ActivateAsync(999);
        notFoundResult.Status.ShouldBe(ResultStatus.NotFound);

        var deletedResult = await service.ActivateAsync(deletedPromo.Id);
        deletedResult.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnNotFoundWhenDeactivatingNonExistentOrDeletedPromotionCode()
    {
        await using var dbContext = NewDbContext(nameof(ReturnNotFoundWhenDeactivatingNonExistentOrDeletedPromotionCode));
        var deletedPromo = new PromotionCode("DELETED", PromotionDiscountType.Percentage, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, PromotionAppliesTo.AllRates)
        {
            IsDeleted = true,
            IsActive = true
        };
        dbContext.PromotionCodes.Add(deletedPromo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var notFoundResult = await service.DeactivateAsync(999);
        notFoundResult.Status.ShouldBe(ResultStatus.NotFound);

        var deletedResult = await service.DeactivateAsync(deletedPromo.Id);
        deletedResult.Status.ShouldBe(ResultStatus.NotFound);
    }
}

