using Rise.Domain.Bookings;
using Rise.Domain.Rooms;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// Refund decision values of a booking for a test email: its last cancellation, or sample values when nothing is cancelled.
/// </summary>
public sealed class RefundDecisionTestValues : IBookingEmailValues
{
    public string TemplateKey => EmailTemplateKeys.RefundDecision;

    public EmailValues Build(Booking booking)
    {
        var cancelled = BookingEmailSamples.LastCancellation(booking);
        var email = cancelled.Count > 0
            ? new RefundDecisionEmail
            {
                GuestName = booking.ContactName,
                GuestEmail = booking.Guest.Email,
                BookingNumber = booking.BookingNumber,
                CheckIn = booking.CheckIn,
                CheckOut = booking.CheckOut,
                CancelledAt = cancelled[0].CancelledAt!.Value,
                Reason = cancelled[0].CancellationReason ?? BookingEmailSamples.SampleReason,
                RemainingRoomCount = booking.ActiveRooms.Count,
                Rooms = cancelled.Select(x => Room(x, x.RefundAmount ?? 0m)).ToList(),
            }
            // nothing cancelled yet: as if the whole booking was cancelled without refund
            : new RefundDecisionEmail
            {
                GuestName = booking.ContactName,
                GuestEmail = booking.Guest.Email,
                BookingNumber = booking.BookingNumber,
                CheckIn = booking.CheckIn,
                CheckOut = booking.CheckOut,
                CancelledAt = DateTime.UtcNow,
                Reason = BookingEmailSamples.SampleReason,
                RemainingRoomCount = 0,
                Rooms = booking.ActiveRooms.Select(x => Room(x, 0m)).ToList(),
            };

        return new EmailValues(
            RefundDecisionEmailContent.SubjectValues(email),
            RefundDecisionEmailContent.BodyValues(email));
    }

    private static RefundDecisionRoom Room(BookingRoom room, decimal refund) => new()
    {
        RoomNumber = room.Room.RoomNumber,
        RoomName = room.Room.RoomType.Name,
        IsRefundable = room.CancellationPolicy is CancellationPolicy.Refundable,
        RefundAmount = refund,
    };
}
