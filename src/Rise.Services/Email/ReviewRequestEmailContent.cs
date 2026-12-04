using System.Globalization;
using static System.Net.WebUtility;
using Rise.Domain.Bookings;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// Placeholder values of the review request template, in the language of the booking, kept apart from SMTP so it can be tested.
/// </summary>
public static class ReviewRequestEmailContent
{
    // the text of the button is not in the template, so it follows the language of the booking like the rest of the e-mail
    private static readonly IReadOnlyDictionary<string, string> ButtonText = new Dictionary<string, string>
    {
        ["en"] = "Write your review",
        ["nl"] = "Schrijf uw beoordeling",
        ["fr"] = "Rédiger votre avis",
        ["de"] = "Bewertung schreiben",
        ["it"] = "Scriva la sua recensione",
        ["pl"] = "Napisz recenzję",
    };

    /// <summary>
    /// Values for the HTML body, everything that comes from users is HTML-encoded.
    /// </summary>
    /// <param name="booking">booking with its guest loaded</param>
    /// <param name="bookingUrl">link to the booking page of the guest, see <see cref="GuestBookingLink"/></param>
    public static IReadOnlyDictionary<string, string> BodyValues(Booking booking, string bookingUrl)
        => new Dictionary<string, string>
        {
            [ReviewRequestPlaceholders.GuestName] = HtmlEncode(booking.ContactName),
            [ReviewRequestPlaceholders.BookingNumber] = HtmlEncode(booking.BookingNumber),
            [ReviewRequestPlaceholders.CheckIn] = HtmlEncode(Date(booking.CheckIn, booking.Language)),
            [ReviewRequestPlaceholders.CheckOut] = HtmlEncode(Date(booking.CheckOut, booking.Language)),
            [ReviewRequestPlaceholders.ReviewLink] = ReviewLink(bookingUrl, booking.Language),
        };

    /// <summary>
    /// Values for the subject, plain text so nothing is encoded. The button is HTML, so it is left out.
    /// </summary>
    public static IReadOnlyDictionary<string, string> SubjectValues(Booking booking) => new Dictionary<string, string>
    {
        [ReviewRequestPlaceholders.GuestName] = booking.ContactName,
        [ReviewRequestPlaceholders.BookingNumber] = booking.BookingNumber,
        [ReviewRequestPlaceholders.CheckIn] = Date(booking.CheckIn, booking.Language),
        [ReviewRequestPlaceholders.CheckOut] = Date(booking.CheckOut, booking.Language),
    };

    private static string ReviewLink(string url, string language)
        => $"<p style='margin-top:1.5rem'><a href='{HtmlEncode(url)}' style='display:inline-block;padding:12px 24px;background:#2c5f8a;color:#fff;text-decoration:none'>"
           + $"{HtmlEncode(ButtonText.GetValueOrDefault(language, ButtonText["en"]))}</a></p>";

    // the month in the language of the e-mail, eg 15 juli 2026
    private static string Date(DateOnly date, string language)
    {
        var culture = ButtonText.ContainsKey(language) ? CultureInfo.GetCultureInfo(language) : CultureInfo.InvariantCulture;
        return date.ToString("d MMMM yyyy", culture);
    }
}
