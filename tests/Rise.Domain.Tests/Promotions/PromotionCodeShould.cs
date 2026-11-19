using Rise.Domain.Promotions;
using Shouldly;

namespace Rise.Domain.Tests.Promotions;

public class PromotionCodeShould
{
    private static PromotionCode CreateValidPromotionCode()
    {
        return new PromotionCode(
            "SUMMER2026",
            PromotionDiscountType.Percentage,
            20m,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 8, 31),
            "guest@example.com",
            PromotionAppliesTo.AllRates);
    }

    [Fact]
    public void BeCreatedWithValidParameters()
    {
        var promo = CreateValidPromotionCode();

        promo.Code.ShouldBe("SUMMER2026");
        promo.DiscountType.ShouldBe(PromotionDiscountType.Percentage);
        promo.Value.ShouldBe(20m);
        promo.ValidFrom.ShouldBe(new DateOnly(2026, 6, 1));
        promo.ValidTo.ShouldBe(new DateOnly(2026, 8, 31));
        promo.EmailRestriction.ShouldBe("guest@example.com");
        promo.AppliesTo.ShouldBe(PromotionAppliesTo.AllRates);
        promo.IsActive.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RefuseNullOrWhitespaceCode(string? code)
    {
        Action act = () => new PromotionCode(
            code!,
            PromotionDiscountType.Percentage,
            10m,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 8, 31),
            null,
            PromotionAppliesTo.AllRates);

        act.ShouldThrow<ArgumentException>();
    }

    [Theory]
    [InlineData("PROMO CODE")]
    [InlineData("CODE!")]
    [InlineData("SAVE@50")]
    public void RefuseInvalidCodeFormat(string code)
    {
        Action act = () => new PromotionCode(
            code,
            PromotionDiscountType.Percentage,
            10m,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 8, 31),
            null,
            PromotionAppliesTo.AllRates);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void RefuseCodeLongerThan50Chars()
    {
        var longCode = new string('A', 51);

        Action act = () => new PromotionCode(
            longCode,
            PromotionDiscountType.Percentage,
            10m,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 8, 31),
            null,
            PromotionAppliesTo.AllRates);

        act.ShouldThrow<ArgumentException>();
    }

    [Theory]
    [InlineData(100.01)]
    [InlineData(150)]
    public void RefusePercentageDiscountExceeding100(decimal value)
    {
        Action act = () => new PromotionCode(
            "DISCOUNT",
            PromotionDiscountType.Percentage,
            value,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 8, 31),
            null,
            PromotionAppliesTo.AllRates);

        act.ShouldThrow<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AllowFixedDiscountExceeding100()
    {
        var promo = new PromotionCode(
            "DISCOUNT",
            PromotionDiscountType.Fixed,
            250m,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 8, 31),
            null,
            PromotionAppliesTo.AllRates);

        promo.Value.ShouldBe(250m);
    }

    [Fact]
    public void RefuseValidToBeforeValidFrom()
    {
        Action act = () => new PromotionCode(
            "DISCOUNT",
            PromotionDiscountType.Percentage,
            10m,
            new DateOnly(2026, 8, 31),
            new DateOnly(2026, 6, 1),
            null,
            PromotionAppliesTo.AllRates);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void UpdateParametersCorrectly()
    {
        var promo = CreateValidPromotionCode();

        promo.Update(
            "AUTUMN2026",
            PromotionDiscountType.Fixed,
            50m,
            new DateOnly(2026, 9, 1),
            new DateOnly(2026, 11, 30),
            "updated@example.com",
            PromotionAppliesTo.NonRefundable,
            false);

        promo.Code.ShouldBe("AUTUMN2026");
        promo.DiscountType.ShouldBe(PromotionDiscountType.Fixed);
        promo.Value.ShouldBe(50m);
        promo.ValidFrom.ShouldBe(new DateOnly(2026, 9, 1));
        promo.ValidTo.ShouldBe(new DateOnly(2026, 11, 30));
        promo.EmailRestriction.ShouldBe("updated@example.com");
        promo.AppliesTo.ShouldBe(PromotionAppliesTo.NonRefundable);
        promo.IsActive.ShouldBeFalse();
    }

    [Fact]
    public void RefuseValidToBeforeValidFromOnUpdate()
    {
        var promo = CreateValidPromotionCode();

        Action act = () => promo.Update(
            "AUTUMN2026",
            PromotionDiscountType.Percentage,
            10m,
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 9, 1),
            null,
            PromotionAppliesTo.AllRates,
            true);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void AllowSwitchingFromFixedWithHighValueToPercentage()
    {
        var promo = new PromotionCode(
            "FIXED150",
            PromotionDiscountType.Fixed,
            150m,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 8, 31),
            null,
            PromotionAppliesTo.AllRates);

        promo.Update(
            "PERC20",
            PromotionDiscountType.Percentage,
            20m,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 8, 31),
            null,
            PromotionAppliesTo.AllRates,
            true);

        promo.Code.ShouldBe("PERC20");
        promo.DiscountType.ShouldBe(PromotionDiscountType.Percentage);
        promo.Value.ShouldBe(20m);
    }

    [Fact]
    public void RefusePercentageDiscountExceeding100OnUpdate()
    {
        var promo = CreateValidPromotionCode();

        Action act = () => promo.Update(
            "PERC150",
            PromotionDiscountType.Percentage,
            150m,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 8, 31),
            null,
            PromotionAppliesTo.AllRates,
            true);

        act.ShouldThrow<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ActivateCorrectly()
    {
        var promo = CreateValidPromotionCode();
        promo.Deactivate();
        promo.IsActive.ShouldBeFalse();

        promo.Activate();
        promo.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void DeactivateCorrectly()
    {
        var promo = CreateValidPromotionCode();
        promo.IsActive.ShouldBeTrue();

        promo.Deactivate();
        promo.IsActive.ShouldBeFalse();
    }
}

