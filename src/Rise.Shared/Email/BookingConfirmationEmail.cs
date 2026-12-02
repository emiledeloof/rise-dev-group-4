namespace Rise.Shared.Email;

/// <summary>
/// All data needed to render and send a booking confirmation email to the guest.
/// </summary>
public class BookingConfirmationEmail
{
    public required string GuestName { get; init; }

    /// <summary>
    /// The guest's email address (the destination of the email).
    /// </summary>
    public required string GuestEmail { get; init; }

    public required string BookingNumber { get; init; }

    /// <summary>
    /// Language of the booking, the email is sent in it (English when the template has no version in it).
    /// </summary>
    public string Language { get; init; } = Common.Languages.Default;

    /// <summary>
    /// true when the guest pays during the stay, the pay on site template is sent instead of the payment one
    /// </summary>
    public bool IsPayOnSite { get; init; }
    public required DateOnly CheckIn { get; init; }
    public required DateOnly CheckOut { get; init; }
    public required int Nights { get; init; }
    public required int Adults { get; init; }

    /// <summary>
    /// One entry per room included in the booking.
    /// </summary>
    public required List<BookingConfirmationRoom> Rooms { get; init; }

    /// <summary>
    /// Extra services billed on the booking (one entry per bill line).
    /// </summary>
    public List<BookingConfirmationExtra> Extras { get; init; } = [];

    /// <summary>
    /// Promotion discount on the rooms, shown as a negative line above the total.
    /// </summary>
    public decimal Discount { get; init; }

    /// <summary>
    /// Amount due for the active rooms after the discount plus the extras, inclusive of VAT (the price the guest paid).
    /// </summary>
    public required decimal TotalAmount { get; init; }

    /// <summary>
    /// Full link to the guest booking page, /booking/details/{AccessToken}. Null leaves the link out of the email.
    /// </summary>
    public string? BookingUrl { get; init; }
}

/// <summary>
/// A single extra service line inside a <see cref="BookingConfirmationEmail"/>.
/// </summary>
public class BookingConfirmationExtra
{
    public required string Description { get; init; }
    public required int Quantity { get; init; }
    public required decimal UnitPrice { get; init; }
    public required decimal Total { get; init; }
}

/// <summary>
/// A single room line inside a <see cref="BookingConfirmationEmail"/>.
/// </summary>
public class BookingConfirmationRoom
{
    public required string RoomNumber { get; init; }
    public required string RoomName { get; init; }

    /// <summary>
    /// Name of the rate as it was at booking time.
    /// </summary>
    public required string RateName { get; init; }

    public required decimal PricePerNight { get; init; }

    /// <summary>
    /// Total for this room for all nights of the stay.
    /// </summary>
    public required decimal Total { get; init; }
}
