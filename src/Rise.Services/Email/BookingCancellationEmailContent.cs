using System.Globalization;
using static System.Net.WebUtility;
using Rise.Domain.Bookings;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// Placeholder values of the booking cancellation template, kept apart from SMTP so it can be tested.
/// </summary>
public static class BookingCancellationEmailContent
{
    /// <summary>
    /// Values for the HTML body, everything that comes from users is HTML-encoded.
    /// </summary>
    /// <param name="booking">booking with its guest, rooms and room types loaded</param>
    /// <param name="cancelledRooms">rooms of this cancellation</param>
    /// <param name="remainingRooms">rooms that stay booked</param>
    public static IReadOnlyDictionary<string, string> BodyValues(
        Booking booking, IEnumerable<BookingRoom> cancelledRooms, IEnumerable<BookingRoom> remainingRooms)
        => new Dictionary<string, string>
        {
            [BookingCancellationPlaceholders.GuestName] = HtmlEncode(booking.ContactName),
            [BookingCancellationPlaceholders.BookingNumber] = HtmlEncode(booking.BookingNumber),
            [BookingCancellationPlaceholders.CheckIn] = HtmlEncode(Date(booking.CheckIn)),
            [BookingCancellationPlaceholders.CheckOut] = HtmlEncode(Date(booking.CheckOut)),
            [BookingCancellationPlaceholders.CancelledRooms] = Rooms(cancelledRooms, booking.Language),
            [BookingCancellationPlaceholders.RemainingRooms] = Rooms(remainingRooms, booking.Language),
        };

    /// <summary>
    /// Values for the subject, plain text so nothing is encoded. The room lists are HTML, so they are left out.
    /// </summary>
    public static IReadOnlyDictionary<string, string> SubjectValues(Booking booking) => new Dictionary<string, string>
    {
        [BookingCancellationPlaceholders.GuestName] = booking.ContactName,
        [BookingCancellationPlaceholders.BookingNumber] = booking.BookingNumber,
        [BookingCancellationPlaceholders.CheckIn] = Date(booking.CheckIn),
        [BookingCancellationPlaceholders.CheckOut] = Date(booking.CheckOut),
    };

    private static string Date(DateOnly date) => date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    private static string Rooms(IEnumerable<BookingRoom> rooms, string language)
    {
        // the room names in the language of the booking, like the rest of the mail
        var names = rooms.Select(x => x.Room.RoomType.NameIn(language)).ToList();
        return names.Count > 0 ? EmailTemplateRenderer.List(names) : "<p>None, the whole booking is cancelled.</p>";
    }
}
