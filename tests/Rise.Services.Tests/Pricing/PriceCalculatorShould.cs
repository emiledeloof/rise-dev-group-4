using Rise.Domain.Promotions;
using Rise.Services.Pricing;

namespace Rise.Services.Tests.Pricing;

/// <summary>
/// tests for <see cref="PriceCalculator"/>, plain c# so no db needed
/// </summary>
public class PriceCalculatorShould
{
    /// <summary>
    /// the total is the price of 1 night times the nb of nights
    /// Theory runs the same test once per InlineData line
    /// </summary>
    [Theory]
    [InlineData(160, 3, 480)]
    [InlineData(160, 1, 160)]
    [InlineData(99.50, 2, 199)]
    public void MultiplyThePriceByTheNights(decimal pricePerNight, int nights, decimal expected)
    {
        PriceCalculator.Total(pricePerNight, nights).ShouldBe(expected);
    }

    [Theory]
    [InlineData(109, true, 20, 130.80)]
    [InlineData(109, true, 0, 109)]
    [InlineData(109, false, 20, 109)]
    [InlineData(10.01, true, 5, 10.51)]
    public void ApplyVatOnlyWhenEnabledAndRoundToCurrencyPrecision(
        decimal price,
        bool isVatEnabled,
        decimal vatPercentage,
        decimal expected)
    {
        PriceCalculator.InclusiveOfVat(price, isVatEnabled, vatPercentage).ShouldBe(expected);
    }

    /// <summary>
    /// a stay without nights is a bug, the calculator refuses it instead of giving a wrong price
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RefuseAStayWithoutNights(int nights)
    {
        // Should.Throw checks that the code inside the lambda throws this exact exception
        Should.Throw<ArgumentOutOfRangeException>(() => PriceCalculator.Total(160m, nights));
    }

    /// <summary>
    /// the VAT inside a price that already holds it, eg 122 at 22 % holds 22
    /// </summary>
    [Theory]
    [InlineData(122, 22, 22)]
    [InlineData(110, 10, 10)]
    [InlineData(100, 0, 0)]
    [InlineData(10, 22, 1.80)]
    public void TakeTheVatOutOfAPriceIncludingVat(decimal gross, decimal vatPercentage, decimal expected)
    {
        PriceCalculator.VatIncluded(gross, vatPercentage).ShouldBe(expected);
    }

    /// <summary>
    /// 79.99 at 21 % for 10 nights is paid 96.79 x 10 = 967.90, the price without VAT comes from that total
    /// so search, confirmation and bill show the same 799.92 and not 79.99 x 10 = 799.90
    /// </summary>
    [Theory]
    [InlineData(122, 22, 100)]
    [InlineData(967.90, 21, 799.92)]
    [InlineData(100, 0, 100)]
    public void TakeTheVatOffATotalLikeTheBill(decimal gross, decimal vatPercentage, decimal expected)
    {
        PriceCalculator.ExclusiveOfVat(gross, vatPercentage).ShouldBe(expected);
    }

    /// <summary>
    /// half a cent goes up, also for an even last cent, the default Math.Round would give 16.66 and 2.12
    /// </summary>
    [Theory]
    [InlineData(16.665, 16.67)]
    [InlineData(2.125, 2.13)]
    [InlineData(2.124, 2.12)]
    [InlineData(-2.125, -2.13)]
    public void RoundHalfACentUp(decimal amount, decimal expected)
    {
        PriceCalculator.RoundToCents(amount).ShouldBe(expected);
    }

    [Fact]
    public void CalculatePercentageDiscountOnEligibleAmountExclVatWithVatEnabled()
    {
        // 200 EUR net, 10% discount = 20 EUR net discount. With 10% VAT = 22.00 EUR gross discount.
        var discount = PriceCalculator.CalculatePromotionDiscount(
            eligibleAmountExclVat: 200m,
            discountType: PromotionDiscountType.Percentage,
            promoValue: 10m,
            isVatEnabled: true,
            vatPercentage: 10m);

        discount.ShouldBe(22.00m);
    }

    [Fact]
    public void CalculatePercentageDiscountOnEligibleAmountExclVatWithVatDisabled()
    {
        // 200 EUR net, 10% discount = 20 EUR net discount. With VAT disabled = 20.00 EUR gross discount.
        var discount = PriceCalculator.CalculatePromotionDiscount(
            eligibleAmountExclVat: 200m,
            discountType: PromotionDiscountType.Percentage,
            promoValue: 10m,
            isVatEnabled: false,
            vatPercentage: 10m);

        discount.ShouldBe(20.00m);
    }

    [Fact]
    public void CalculateFixedDiscountOnEligibleAmountExclVatWithVatEnabled()
    {
        // 200 EUR net, 50 EUR fixed discount. With 10% VAT = 55.00 EUR gross discount.
        var discount = PriceCalculator.CalculatePromotionDiscount(
            eligibleAmountExclVat: 200m,
            discountType: PromotionDiscountType.Fixed,
            promoValue: 50m,
            isVatEnabled: true,
            vatPercentage: 10m);

        discount.ShouldBe(55.00m);
    }

    [Fact]
    public void CapFixedDiscountToEligibleAmountExclVat()
    {
        // 200 EUR net, 300 EUR fixed discount -> capped to 200 EUR net discount. With 10% VAT = 220.00 EUR gross discount.
        var discount = PriceCalculator.CalculatePromotionDiscount(
            eligibleAmountExclVat: 200m,
            discountType: PromotionDiscountType.Fixed,
            promoValue: 300m,
            isVatEnabled: true,
            vatPercentage: 10m);

        discount.ShouldBe(220.00m);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(-10, 10)]
    [InlineData(100, 0)]
    [InlineData(100, -5)]
    public void ReturnZeroDiscountForInvalidInputs(decimal eligibleNet, decimal promoValue)
    {
        var discount = PriceCalculator.CalculatePromotionDiscount(
            eligibleAmountExclVat: eligibleNet,
            discountType: PromotionDiscountType.Percentage,
            promoValue: promoValue,
            isVatEnabled: true,
            vatPercentage: 10m);

        discount.ShouldBe(0m);
    }

    [Fact]
    public void DistributePercentageDiscountAcrossRooms()
    {
        // 2 rooms: 100 EUR and 200 EUR net, 20% discount, 10% VAT
        // Room 1: 100 * 20% = 20 net, with VAT = 22.00 EUR
        // Room 2: 200 * 20% = 40 net, with VAT = 44.00 EUR
        var discounts = PriceCalculator.DistributePromotionDiscount(
            [100m, 200m],
            PromotionDiscountType.Percentage,
            20m,
            isVatEnabled: true,
            vatPercentage: 10m);

        discounts.Length.ShouldBe(2);
        discounts[0].ShouldBe(22.00m);
        discounts[1].ShouldBe(44.00m);
    }

    [Fact]
    public void DistributeFixedDiscountProportionallyAcrossRooms()
    {
        // 2 rooms: 100 EUR and 100 EUR net, 50 EUR fixed discount without VAT
        var discounts = PriceCalculator.DistributePromotionDiscount(
            [100m, 100m],
            PromotionDiscountType.Fixed,
            50m,
            isVatEnabled: false,
            vatPercentage: 0m);

        discounts.Length.ShouldBe(2);
        discounts[0].ShouldBe(25.00m);
        discounts[1].ShouldBe(25.00m);
        discounts.Sum().ShouldBe(50.00m);
    }

    [Fact]
    public void DistributeFixedDiscountWithRoundingRemainder()
    {
        // 3 rooms of 100 EUR net each = 300 EUR total. 50 EUR fixed discount without VAT.
        // Room 0: 50 * (100/300) = 16.67
        // Room 1: 50 * (100/300) = 16.67
        // Room 2: 50 - 33.34 = 16.66
        var discounts = PriceCalculator.DistributePromotionDiscount(
            [100m, 100m, 100m],
            PromotionDiscountType.Fixed,
            50m,
            isVatEnabled: false,
            vatPercentage: 0m);

        discounts.Length.ShouldBe(3);
        discounts[0].ShouldBe(16.67m);
        discounts[1].ShouldBe(16.67m);
        discounts[2].ShouldBe(16.66m);
        discounts.Sum().ShouldBe(50.00m);
    }
}
