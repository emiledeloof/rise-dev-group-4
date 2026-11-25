using Rise.Services.Email;
using Rise.Shared.Email;

namespace Rise.Services.Tests.Email;

/// <summary>
/// tests for the text of <see cref="SmtpEmailService"/>
/// </summary>
public class SmtpEmailServiceShould
{
    private static BookingConfirmationEmail Email(string? bookingUrl) => new()
    {
        GuestName = "Marie Dubois",
        GuestEmail = "marie.dubois@example.com",
        BookingNumber = "20261030-SVM-000001",
        CheckIn = new DateOnly(2026, 11, 1),
        CheckOut = new DateOnly(2026, 11, 4),
        Nights = 3,
        Adults = 2,
        TotalAmount = 327m,
        Rooms = [],
        BookingUrl = bookingUrl,
    };

    [Fact]
    public void LinkToTheBooking()
        => SmtpEmailService.BuildHtmlBody(Email("https://rise.example.com/booking/details/0123")).ShouldContain("<a href='https://rise.example.com/booking/details/0123'");

    [Fact]
    public void EncodeTheLink()
        => SmtpEmailService.BuildHtmlBody(Email("https://rise.example.com/'><script>")).ShouldNotContain("<script>");

    [Fact]
    public void LeaveTheLinkOutWithoutUrl()
        => SmtpEmailService.BuildHtmlBody(Email(null)).ShouldNotContain("<a ");
}
