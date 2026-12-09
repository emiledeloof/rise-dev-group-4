namespace Rise.Shared.Email;

/// <summary>
/// All data needed to render and send the refund decision email after the admin cancelled rooms of a booking.
/// </summary>
public class RefundDecisionEmail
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
    public required DateOnly CheckIn { get; init; }
    public required DateOnly CheckOut { get; init; }

    /// <summary>
    /// When the rooms were cancelled, in UTC.
    /// </summary>
    public required DateTime CancelledAt { get; init; }

    /// <summary>
    /// Reason the admin entered in the cancel dialog.
    /// </summary>
    public required string Reason { get; init; }

    /// <summary>
    /// The rooms cancelled by this cancellation, each with its own refund.
    /// </summary>
    public required List<RefundDecisionRoom> Rooms { get; init; }

    /// <summary>
    /// Nb of rooms still booked, 0 means the whole booking is cancelled.
    /// </summary>
    public required int RemainingRoomCount { get; init; }

    /// <summary>
    /// Sum of the refunds of the cancelled rooms.
    /// </summary>
    public decimal TotalRefund => Rooms.Sum(x => x.RefundAmount);
}

/// <summary>
/// A single cancelled room inside a <see cref="RefundDecisionEmail"/>.
/// </summary>
public class RefundDecisionRoom
{
    public required string RoomNumber { get; init; }
    public required string RoomName { get; init; }

    /// <summary>
    /// Whether the rate of the room was refundable at booking time.
    /// </summary>
    public required bool IsRefundable { get; init; }

    /// <summary>
    /// Refund the admin decided on, 0 means no refund.
    /// </summary>
    public required decimal RefundAmount { get; init; }
}
