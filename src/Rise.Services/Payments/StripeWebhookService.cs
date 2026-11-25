using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Rise.Domain.Bookings;
using Rise.Persistence;
using Rise.Shared.Common;
using Rise.Shared.Email;
using Stripe;

namespace Rise.Services.Payments;

/// <summary>
/// Updates local payments after Stripe has verified a completed Checkout Session
/// and sends a booking confirmation email to the guest.
/// </summary>
public sealed class StripeWebhookService(
    ApplicationDbContext dbContext,
    IStripePaymentGateway paymentGateway,
    IEmailService emailService,
    IConfiguration configuration) : IStripeWebhookService
{
    private static readonly TimeSpan EmailTimeout = TimeSpan.FromSeconds(10);

    public async Task<Result> HandleCheckoutSessionCompletedAsync(
        StripeCheckoutSessionCompleted payment,
        CancellationToken cancellationToken = default)
    {
        var localPayment = await dbContext.Payments
            .Include(x => x.Booking)
                .ThenInclude(b => b.Guest)
            .Include(x => x.Booking)
                .ThenInclude(b => b.BillLines)
            .Include(x => x.Booking)
                .ThenInclude(b => b.Rooms)
                    .ThenInclude(br => br.Room)
                        .ThenInclude(r => r.RoomType)
            .SingleOrDefaultAsync(x => x.Id == payment.PaymentId, cancellationToken);

        if (localPayment is null)
            return Result.NotFound($"Payment with Id '{payment.PaymentId}' was not found.");

        if (!string.Equals(localPayment.StripeCheckoutSession, payment.SessionId, StringComparison.Ordinal))
            return Result.Invalid(new ValidationError("The Stripe Checkout Session does not match the payment."));

        if (localPayment.IsPaid)
            return Result.Success();

        var details = await TryGetPaymentDetailsAsync(payment.SessionId, cancellationToken);

        localPayment.MarkAsPaid(details?.PaidAt ?? payment.PaidAt);
        if (details is not null)
            localPayment.SetStripePaymentDetails(details.PaymentIntentId, details.ReceiptUrl, details.CardBrand, details.CardLast4);

        await dbContext.SaveChangesAsync(cancellationToken);

        // ! the guest can finish an open checkout created before the admin cancelled rooms, then it charges the old amount
        // a checkout created after the cancellation only charges the remaining rooms, so compare the amount instead of the cancellation
        // the money is real so it stays paid, the admin detail page shows a warning, the refund is done by hand
        var booking = localPayment.Booking;
        var overpaid = localPayment.Amount - booking.AmountDue;
        if (overpaid > 0)
            Log.Warning("Payment {PaymentId} of booking {BookingNumber} is {Overpaid} more than the remaining rooms and extras cost, refund the difference by hand.",
                localPayment.Id, booking.BookingNumber, overpaid);

        // not the request token: if Stripe disconnects the email is cancelled and the retry skips it (already paid)
        await SendConfirmationEmailAsync(localPayment.Booking);

        return Result.Success();
    }

    /// <summary>
    /// Builds and sends the booking confirmation email to the guest.
    /// Email failures are caught and logged so a transient SMTP error never causes the
    /// webhook to report failure to Stripe (which would trigger a retry).
    /// </summary>
    private async Task SendConfirmationEmailAsync(Booking booking)
    {
        // all rooms were cancelled before the payment, the overpaid warning above covers the refund
        if (booking.IsCancelled)
        {
            Log.Information("Skipping the confirmation email for booking {BookingNumber}, all its rooms are cancelled.",
                booking.BookingNumber);
            return;
        }

        try
        {
            var nights = booking.CheckOut.DayNumber - booking.CheckIn.DayNumber;
            var email = new BookingConfirmationEmail
            {
                GuestName = booking.Guest.Name,
                GuestEmail = booking.Guest.Email,
                BookingNumber = booking.BookingNumber,
                CheckIn = booking.CheckIn,
                CheckOut = booking.CheckOut,
                Nights = nights,
                Adults = booking.Adults,
                // cancelled rooms are left out, the total is what the guest pays after the discount plus the extras
                TotalAmount = booking.AmountDue,
                Discount = booking.ActivePromotionDiscount,
                Rooms = booking.ActiveRooms
                    .Select(r => new BookingConfirmationRoom
                    {
                        RoomNumber = r.Room.RoomNumber,
                        RoomName = r.Room.RoomType.Name,
                        RateName = r.RateName,
                        PricePerNight = r.PricePerNight,
                        Total = r.TotalPrice,
                    })
                    .ToList(),
                Extras = booking.BillLines
                    .Where(x => !x.IsDeleted)
                    .Select(x => new BookingConfirmationExtra
                    {
                        Description = x.Description,
                        Quantity = x.Quantity,
                        UnitPrice = x.UnitPrice,
                        Total = x.Total,
                    })
                    .ToList(),
                BookingUrl = BookingUrl(booking),
            };

            using var timeout = new CancellationTokenSource(EmailTimeout);
            await emailService.SendBookingConfirmationAsync(email, timeout.Token);
        }
        catch (Exception ex)
        {
            Log.Error(ex,
                "Failed to send confirmation email for booking {BookingNumber}. The payment is still marked as paid.",
                booking.BookingNumber);
        }
    }

    /// <summary>
    /// The site is the one Stripe sends the guest back to after paying, so there is no second url to configure.
    /// ! not the host of the request: Stripe calls the webhook, the guest doesn't, and a host header can be faked
    /// </summary>
    private string? BookingUrl(Booking booking)
    {
        if (Uri.TryCreate(configuration["Stripe:SuccessUrl"], UriKind.Absolute, out var successUrl)
            && (successUrl.Scheme == Uri.UriSchemeHttp || successUrl.Scheme == Uri.UriSchemeHttps))
        {
            return $"{successUrl.GetLeftPart(UriPartial.Authority)}/booking/details/{booking.AccessToken}";
        }

        Log.Warning("Stripe:SuccessUrl is not a valid url, the confirmation email of booking {BookingNumber} has no link.", booking.BookingNumber);
        return null;
    }

    /// <summary>
    /// The verified webhook already proves the payment, so the extra Stripe details are optional.
    /// </summary>
    private async Task<StripePaymentDetails?> TryGetPaymentDetailsAsync(string sessionId, CancellationToken cancellationToken)
    {
        try
        {
            return await paymentGateway.GetPaymentDetailsAsync(sessionId, cancellationToken);
        }
        catch (StripeException exception)
        {
            Log.Warning(exception, "Could not load the Stripe payment details for Checkout Session {SessionId}.", sessionId);
            return null;
        }
    }
}
