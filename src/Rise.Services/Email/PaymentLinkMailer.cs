using Rise.Domain.Bookings;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// E-mails the Stripe link of a payment to the guest, with the template the admin can edit, in the language of the booking.
/// </summary>
public sealed class PaymentLinkMailer(StoredEmailTemplateRenderer renderer, IEmailSender emailSender)
{
    // the admin waits for the answer, a mail server that hangs must not hold the page
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Never throws, a failure is logged and returned as false, so nothing is held for an e-mail the guest never got.
    /// </summary>
    /// <param name="booking">booking with its guest loaded</param>
    /// <param name="payment">unpaid Stripe payment of the booking with its link</param>
    /// <returns>true when the e-mail went out</returns>
    public async Task<bool> SendAsync(Booking booking, Payment payment, CancellationToken ct = default)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(Timeout);

            // without the template in the database (an environment that doesn't seed) the default text is sent
            var email = await renderer.RenderAsync(
                EmailTemplateKeys.PaymentLink,
                booking.Language,
                PaymentLinkEmailContent.SubjectValues(booking, payment.Amount),
                PaymentLinkEmailContent.BodyValues(booking, payment.Amount, payment.StripeCheckoutUrl!, booking.LinkHoldsRooms(DateTime.UtcNow)),
                timeout.Token);

            await emailSender.SendAsync(booking.Guest.Email, booking.Guest.Name, email.Subject, email.HtmlBody, timeout.Token);
            Log.Information("Payment link {PaymentId} of booking {BookingNumber} sent to the guest.", payment.Id, booking.BookingNumber);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "The payment link {PaymentId} of booking {BookingNumber} was not sent.", payment.Id, booking.BookingNumber);
            return false;
        }
    }
}
