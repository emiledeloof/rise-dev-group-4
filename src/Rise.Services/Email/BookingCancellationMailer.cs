using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Bookings;
using Rise.Domain.Email;
using Rise.Persistence;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// Confirms a cancellation to the guest by email, with the template the admin can edit.
/// </summary>
public sealed class BookingCancellationMailer(ApplicationDbContext dbContext, IEmailSender emailSender)
{
    // the guest waits for the answer of the page, a mail server that hangs must not hold it up
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// ! call it after the cancellation is saved. Never throws: the rooms are cancelled, a failed email must not undo
    /// or hide that. No token of the request either, a guest who closes the page still gets the email.
    /// </summary>
    /// <param name="booking">cancelled booking, with its guest, rooms and room types loaded</param>
    /// <param name="cancelledRooms">rooms of this cancellation, not the ones cancelled earlier</param>
    public async Task SendAsync(Booking booking, IReadOnlyCollection<BookingRoom> cancelledRooms)
    {
        try
        {
            using var timeout = new CancellationTokenSource(Timeout);

            // without the template in the database (an environment that doesn't seed) the default text is sent
            var template = await dbContext.EmailTemplates
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Key == EmailTemplateKeys.BookingCancellation && !x.IsDeleted, timeout.Token);

            var text = new Dictionary<string, string>
            {
                [BookingCancellationPlaceholders.GuestName] = booking.Guest.Name,
                [BookingCancellationPlaceholders.BookingNumber] = booking.BookingNumber,
                [BookingCancellationPlaceholders.CheckIn] = Date(booking.CheckIn),
                [BookingCancellationPlaceholders.CheckOut] = Date(booking.CheckOut),
            };
            var html = new Dictionary<string, string>
            {
                [BookingCancellationPlaceholders.CancelledRooms] = Rooms(cancelledRooms),
                [BookingCancellationPlaceholders.RemainingRooms] = Rooms(booking.ActiveRooms),
            };

            await emailSender.SendAsync(
                booking.Guest.Email,
                booking.Guest.Name,
                EmailTemplateRenderer.Subject(template?.Subject ?? DefaultEmailTemplates.BookingCancellationSubject, text),
                EmailTemplateRenderer.Body(template?.Body ?? DefaultEmailTemplates.BookingCancellationBody, text, html),
                timeout.Token);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "The cancellation email of booking {BookingNumber} was not sent, the cancellation itself is saved.", booking.BookingNumber);
        }
    }

    private static string Date(DateOnly date) => date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    private static string Rooms(IEnumerable<BookingRoom> rooms)
    {
        var names = rooms.Select(x => x.Room.RoomType.Name).ToList();
        return names.Count > 0 ? EmailTemplateRenderer.List(names) : "<p>None, the whole booking is cancelled.</p>";
    }
}
