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
}

