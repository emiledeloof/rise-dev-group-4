using Microsoft.Extensions.Configuration;
using Rise.Domain.Bookings;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// Sends the booking confirmation to the guest, after a Stripe payment or right away for a pay on site booking.
/// </summary>
public sealed class BookingConfirmationMailer(IEmailService emailService, IConfiguration configuration)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// ! call it after the booking is saved. Never throws: a failed email must not undo the payment or the booking.
    /// No token of the request either, a guest who closes the page still gets the email.
    /// </summary>
    /// <param name="booking">booking with its guest, bill lines, rooms and room types loaded</param>
    public async Task SendAsync(Booking booking)
    {
        // all rooms were cancelled before the payment, nothing to confirm
        if (booking.IsCancelled)
        {
            Log.Information("Skipping the confirmation email for booking {BookingNumber}, all its rooms are cancelled.",
                booking.BookingNumber);
            return;
        }

        try
        {
            var email = BookingConfirmationEmailFactory.Create(booking, BookingUrl(booking));

            using var timeout = new CancellationTokenSource(Timeout);
            await emailService.SendBookingConfirmationAsync(email, timeout.Token);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to send confirmation email for booking {BookingNumber}. The booking is still saved.",
                booking.BookingNumber);
        }
    }

    private string? BookingUrl(Booking booking)
    {
        var url = GuestBookingLink.Create(configuration, booking.AccessToken);
        if (url is null)
            Log.Warning("Stripe:SuccessUrl is not a valid url, the confirmation email of booking {BookingNumber} has no link.", booking.BookingNumber);

        return url;
    }
}
