namespace Rise.Shared.ExtraServices;

/// <summary>
/// how many of an extra a guest can book and what it costs, shared so the extras page and the server count the same way
/// the quantity the guest picks is nights for a per night extra, guests for a once per person extra, 0 or 1 otherwise
/// </summary>
public static class ExtraServicePricing
{
    /// <summary>
    /// most the guest can pick for the stay
    /// a per night extra is offered on the days after arrival (client decision: no breakfast on the arrival day),
    /// a stay of 3 nights has 3 such days, so the max is the nb of nights
    /// </summary>
    public static int MaxQuantity(ChargeCadence cadence, bool isPerPerson, int nights, int adults) => cadence switch
    {
        ChargeCadence.PerNight => nights,
        _ => isPerPerson ? adults : 1,
    };

    /// <summary>
    /// units on the bill for the picked quantity, a per night per person extra counts every guest each day
    /// eg breakfast for 3 days and 2 guests is 6 units
    /// </summary>
    public static int Units(ChargeCadence cadence, bool isPerPerson, int quantity, int adults)
        => cadence == ChargeCadence.PerNight && isPerPerson ? quantity * adults : quantity;

    /// <summary>
    /// price of the picked quantity for the whole stay
    /// </summary>
    public static decimal Total(decimal price, ChargeCadence cadence, bool isPerPerson, int quantity, int adults)
        => price * Units(cadence, isPerPerson, quantity, adults);
}
