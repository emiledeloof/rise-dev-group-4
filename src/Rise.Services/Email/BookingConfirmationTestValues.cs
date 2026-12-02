using Microsoft.Extensions.Configuration;
using Rise.Domain.Bookings;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// Booking confirmation values of a booking for a test email.
/// </summary>
public sealed class BookingConfirmationTestValues(IConfiguration configuration, string templateKey = EmailTemplateKeys.BookingConfirmation) : IBookingEmailValues
{
    // the same values serve the payment and the pay on site confirmation
    public string TemplateKey => templateKey;

    public EmailValues Build(Booking booking)
    {
        var email = BookingConfirmationEmailFactory.Create(booking, SampleBookingUrl());
        return new EmailValues(
            BookingConfirmationEmailContent.SubjectValues(email),
            BookingConfirmationEmailContent.BodyValues(email));
    }

    /// <summary>
    /// ! not the access token of the guest, the test email can go to any address, the button only has to show up
    /// </summary>
    private string? SampleBookingUrl()
    {
        if (Uri.TryCreate(configuration["Stripe:SuccessUrl"], UriKind.Absolute, out var successUrl)
            && (successUrl.Scheme == Uri.UriSchemeHttp || successUrl.Scheme == Uri.UriSchemeHttps))
        {
            return $"{successUrl.GetLeftPart(UriPartial.Authority)}/booking/details/test";
        }

        return null;
    }
}
