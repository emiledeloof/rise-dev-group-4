namespace Rise.Domain.Bookings;

/// <summary>
/// A free line on the bill of a <see cref="Booking"/> for something the guest used, eg minibar or an excursion,
/// created via <see cref="Booking.AddBillLine"/>. A free line the admin types in, or an extra service of the catalogue
/// with its name and price copied at the time it was added, see <see cref="ExtraServiceId"/>.
/// created via <see cref="Booking.AddBillLine"/>. Not linked to a service catalogue, the admin types it in.
/// The extras a guest books with the rooms (eg breakfast) are copied in as lines too, with their price at booking time.
/// </summary>
public class BillLine : Entity
{
    public const int DescriptionMaxLength = 200;

    public Booking Booking { get; private set; } = default!;
    public string Description { get; private set; } = default!;
    public int Quantity { get; private set; }

    /// <summary>
    /// Price of 1 unit including VAT, like the room prices.
    /// </summary>
    public decimal UnitPrice { get; private set; }

    /// <summary>
    /// VAT pct included in <see cref="UnitPrice"/>, eg 22.
    /// </summary>
    public decimal VatPercentage { get; private set; }

    public decimal Total => Quantity * UnitPrice;

    /// <summary>
    /// The extra service of the catalogue this line was made from, null for a free line like minibar.
    /// Only tells them apart on the bill, the line keeps its own copy of the description and price.
    /// </summary>
    public int? ExtraServiceId { get; private set; }

    /// <summary>
    /// Entity Framework Core Constructor
    /// </summary>
    private BillLine()
    {
    }

    internal BillLine(Booking booking, string description, int quantity, decimal unitPrice, decimal vatPercentage, int? extraServiceId = null)
    {
        Booking = Guard.Against.Null(booking);
        ExtraServiceId = extraServiceId;
        Update(description, quantity, unitPrice, vatPercentage);
    }

    public void Update(string description, int quantity, decimal unitPrice, decimal vatPercentage)
    {
        Guard.Against.NullOrWhiteSpace(description);
        Guard.Against.StringTooLong(description.Trim(), DescriptionMaxLength, nameof(description));

        Description = description.Trim();
        Quantity = Guard.Against.NegativeOrZero(quantity);
        UnitPrice = Guard.Against.NegativeOrZero(unitPrice);
        VatPercentage = Guard.Against.OutOfRange(vatPercentage, nameof(vatPercentage), 0m, 100m);
    }
}
