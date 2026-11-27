using Rise.Domain.Bookings;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// Booking cancellation values of a booking for a test email: its last cancellation,
/// or all rooms as cancelled when nothing is cancelled yet.
/// </summary>
public sealed class BookingCancellationTestValues : IBookingEmailValues
{
    public string TemplateKey => EmailTemplateKeys.BookingCancellation;

    public EmailValues Build(Booking booking)
    {
        var cancelled = BookingEmailSamples.LastCancellation(booking);
        var cancelledRooms = cancelled.Count > 0 ? cancelled : booking.ActiveRooms;
        IReadOnlyList<BookingRoom> remainingRooms = cancelled.Count > 0 ? booking.ActiveRooms : [];

        return new EmailValues(
            BookingCancellationEmailContent.SubjectValues(booking),
            BookingCancellationEmailContent.BodyValues(booking, cancelledRooms, remainingRooms));
    }
}
