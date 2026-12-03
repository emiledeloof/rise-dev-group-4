using Rise.Domain.Bookings;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// Payment link values of a booking for a test email: its last open link,
/// or a sample link for what is still due when the booking has none.
/// </summary>
public sealed class PaymentLinkTestValues : IBookingEmailValues
{
    public const string SampleCheckoutUrl = "https://checkout.stripe.com/c/pay/cs_test_sample";

    public string TemplateKey => EmailTemplateKeys.PaymentLink;

    public EmailValues Build(Booking booking)
    {
        var open = booking.Payments
            .Where(x => !x.IsDeleted && x.HasOpenLink)
            .OrderByDescending(x => x.Id)
            .FirstOrDefault();
        var amount = open?.Amount ?? Math.Max(booking.AmountDue - booking.PaidAmount, 0.01m);
        var url = open?.StripeCheckoutUrl ?? SampleCheckoutUrl;

        return new EmailValues(
            PaymentLinkEmailContent.SubjectValues(booking, amount),
            PaymentLinkEmailContent.BodyValues(booking, amount, url, booking.LinkHoldsRooms(DateTime.UtcNow)));
    }
}
