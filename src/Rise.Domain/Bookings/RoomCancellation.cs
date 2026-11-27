namespace Rise.Domain.Bookings;

/// <summary>
/// A room to cancel and the refund decided for it, passed to <see cref="Booking.CancelRooms"/>.
/// No refund amount means the admin still has to decide, eg when the guest cancels online.
/// </summary>
public sealed record RoomCancellation(BookingRoom Room, decimal? RefundAmount);
