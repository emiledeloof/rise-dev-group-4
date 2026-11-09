using Rise.Shared.ExtraServices;
using Shouldly;

namespace Rise.Client.ExtraServices;

/// <summary>
/// tests for <see cref="ExtraServicePricing"/>, the extras page and the server count with it
/// a stay of 3 nights for 2 guests
/// </summary>
public class ExtraServicePricingShould
{
    [Theory]
    // per night: the days after arrival, so never more than the nights (no breakfast on the arrival day)
    [InlineData(ChargeCadence.PerNight, true, 3)]
    [InlineData(ChargeCadence.PerNight, false, 3)]
    // once per person: each guest
    [InlineData(ChargeCadence.Once, true, 2)]
    // once per stay: on or off
    [InlineData(ChargeCadence.Once, false, 1)]
    public void LimitTheQuantityToTheStay(ChargeCadence cadence, bool isPerPerson, int expected)
    {
        ExtraServicePricing.MaxQuantity(cadence, isPerPerson, nights: 3, adults: 2).ShouldBe(expected);
    }

    [Theory]
    // breakfast 18 x 3 days x 2 guests
    [InlineData(ChargeCadence.PerNight, true, 3, 108)]
    // beach chairs 18 x 3 days
    [InlineData(ChargeCadence.PerNight, false, 3, 54)]
    // wine tasting 18 x 2 guests
    [InlineData(ChargeCadence.Once, true, 2, 36)]
    [InlineData(ChargeCadence.Once, false, 1, 18)]
    [InlineData(ChargeCadence.PerNight, true, 0, 0)]
    public void PriceThePickedQuantity(ChargeCadence cadence, bool isPerPerson, int quantity, decimal expected)
    {
        ExtraServicePricing.Total(18m, cadence, isPerPerson, quantity, adults: 2).ShouldBe(expected);
    }
}
