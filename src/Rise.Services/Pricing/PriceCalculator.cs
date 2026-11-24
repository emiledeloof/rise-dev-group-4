using Rise.Domain.Promotions;

namespace Rise.Services.Pricing;

/// <summary>
/// price rules of a stay, one place so promos and discounts can be added here later
/// </summary>
public static class PriceCalculator
{
    /// <summary>
    /// total price of a room for the whole stay, eg 160 per night for 3 nights gives 480
    /// </summary>
    /// <param name="pricePerNight">price of 1 night, from the room rate</param>
    /// <param name="nights">nb of nights of the stay, at least 1</param>
    public static decimal Total(decimal pricePerNight, int nights)
    {
        // a stay always has at least 1 night, the StayPeriod validator checks it before
        // fail loudly if it's ever called with 0 or less, a wrong price is worse than a crash
        if (nights <= 0) throw new ArgumentOutOfRangeException(nameof(nights), "A stay has at least 1 night.");

        // price of 1 night times the nb of nights
        return pricePerNight * nights;
    }

    /// <summary>
    /// Rounds an amount to cents, half a cent goes up like on a bill, eg 16.665 gives 16.67.
    /// Every calculated amount uses it, so prices, VAT and refunds round the same way.
    /// </summary>
    public static decimal RoundToCents(decimal amount)
        => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Applies VAT to a nightly price and rounds the result to the currency precision.
    /// </summary>
    public static decimal InclusiveOfVat(decimal price, bool isVatEnabled, decimal vatPercentage)
        => isVatEnabled && vatPercentage > 0m
            ? RoundToCents(price * (1m + vatPercentage / 100m))
            : price;

    /// <summary>
    /// VAT included in a price that already holds VAT, rounded to the currency precision, eg 122 at 22 % gives 22.
    /// </summary>
    public static decimal VatIncluded(decimal grossAmount, decimal vatPercentage)
        => vatPercentage > 0m
            ? RoundToCents(grossAmount - grossAmount / (1m + vatPercentage / 100m))
            : 0m;

    /// <summary>
    /// Price without the VAT it holds, eg 122 at 22 % gives 100.
    /// Worked out from the gross amount like the bill, so every screen shows the same number.
    /// </summary>
    public static decimal ExclusiveOfVat(decimal grossAmount, decimal vatPercentage)
        => grossAmount - VatIncluded(grossAmount, vatPercentage);

    /// <summary>
    /// Calculates the promotion discount amount (inclusive of VAT if applicable)
    /// based on the eligible accommodation amount excluding VAT.
    /// </summary>
    public static decimal CalculatePromotionDiscount(
        decimal eligibleAmountExclVat,
        PromotionDiscountType discountType,
        decimal promoValue,
        bool isVatEnabled,
        decimal vatPercentage)
    {
        if (eligibleAmountExclVat <= 0m || promoValue <= 0m)
            return 0m;

        var netDiscount = discountType == PromotionDiscountType.Percentage
            ? RoundToCents(eligibleAmountExclVat * (Math.Min(100m, promoValue) / 100m))
            : Math.Min(promoValue, eligibleAmountExclVat);

        return InclusiveOfVat(netDiscount, isVatEnabled, vatPercentage);
    }

    /// <summary>
    /// Calculates the promotion discount for each eligible accommodation item (room),
    /// distributing a fixed discount proportionally according to the room amounts,
    /// and ensuring the sum of room discounts equals the total promotion discount.
    /// </summary>
    public static decimal[] DistributePromotionDiscount(
        IReadOnlyList<decimal> eligibleAmountsExclVat,
        PromotionDiscountType discountType,
        decimal promoValue,
        bool isVatEnabled,
        decimal vatPercentage)
    {
        if (eligibleAmountsExclVat.Count == 0 || promoValue <= 0m)
            return new decimal[eligibleAmountsExclVat.Count];

        var totalEligibleExclVat = eligibleAmountsExclVat.Sum();
        if (totalEligibleExclVat <= 0m)
            return new decimal[eligibleAmountsExclVat.Count];

        var totalGrossDiscount = CalculatePromotionDiscount(
            totalEligibleExclVat,
            discountType,
            promoValue,
            isVatEnabled,
            vatPercentage);

        if (totalGrossDiscount <= 0m)
            return new decimal[eligibleAmountsExclVat.Count];

        var result = new decimal[eligibleAmountsExclVat.Count];

        if (discountType == PromotionDiscountType.Percentage)
        {
            for (var i = 0; i < eligibleAmountsExclVat.Count; i++)
            {
                result[i] = CalculatePromotionDiscount(
                    eligibleAmountsExclVat[i],
                    discountType,
                    promoValue,
                    isVatEnabled,
                    vatPercentage);
            }
            return result;
        }

        // Fixed discount: distribute proportionally across rooms, with remainder to last room
        var allocated = 0m;
        for (var i = 0; i < eligibleAmountsExclVat.Count - 1; i++)
        {
            var share = RoundToCents(totalGrossDiscount * (eligibleAmountsExclVat[i] / totalEligibleExclVat));
            result[i] = share;
            allocated += share;
        }
        result[^1] = Math.Max(0m, totalGrossDiscount - allocated);

        return result;
    }
}
