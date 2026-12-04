using Microsoft.Extensions.Configuration;
using Rise.Domain.Bookings;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// Review request values of a booking for a test email.
/// </summary>
public sealed class ReviewRequestTestValues(IConfiguration configuration) : IBookingEmailValues
{
    public string TemplateKey => EmailTemplateKeys.ReviewRequest;

    /// <summary>
    /// ! not the access token of the guest, the test email can go to any address, the button only has to show up
    /// </summary>
    public EmailValues Build(Booking booking) => new(
        ReviewRequestEmailContent.SubjectValues(booking),
        ReviewRequestEmailContent.BodyValues(booking, GuestBookingLink.Create(configuration, "test") ?? "#"));
}
