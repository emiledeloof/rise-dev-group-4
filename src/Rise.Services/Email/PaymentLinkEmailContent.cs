using System.Globalization;
using static System.Net.WebUtility;
using Rise.Domain.Bookings;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// Placeholder values of the payment link template, kept apart from SMTP so it can be tested.
/// </summary>
public static class PaymentLinkEmailContent
{
    /// <summary>
    /// Values for the HTML body, everything that comes from users is HTML-encoded.
    /// </summary>
    /// <param name="booking">booking with its guest loaded</param>
    /// <param name="amount">what the link charges</param>
    /// <param name="checkoutUrl">the Stripe payment page</param>
    /// <param name="roomsHeld">the rooms are freed when the link runs out, see <see cref="Booking.LinkHoldsRooms"/></param>
    public static IReadOnlyDictionary<string, string> BodyValues(Booking booking, decimal amount, string checkoutUrl, bool roomsHeld)
        => new Dictionary<string, string>
        {
            [PaymentLinkPlaceholders.GuestName] = HtmlEncode(booking.Guest.Name),
            [PaymentLinkPlaceholders.BookingNumber] = HtmlEncode(booking.BookingNumber),
            [PaymentLinkPlaceholders.CheckIn] = HtmlEncode(Date(booking.CheckIn)),
            [PaymentLinkPlaceholders.CheckOut] = HtmlEncode(Date(booking.CheckOut)),
            [PaymentLinkPlaceholders.Amount] = HtmlEncode(Euro(amount)),
            [PaymentLinkPlaceholders.ValidMinutes] = ValidMinutes(),
            [PaymentLinkPlaceholders.PaymentLink] = Button(checkoutUrl, booking.Language),
            [PaymentLinkPlaceholders.RoomsHeld] = roomsHeld ? HtmlEncode(RoomsHeldSentence(booking.Language)) : string.Empty,
        };

    /// <summary>
    /// Values for the subject, plain text so nothing is encoded. The button is HTML, so it is left out.
    /// </summary>
    public static IReadOnlyDictionary<string, string> SubjectValues(Booking booking, decimal amount)
        => new Dictionary<string, string>
        {
            [PaymentLinkPlaceholders.GuestName] = booking.Guest.Name,
            [PaymentLinkPlaceholders.BookingNumber] = booking.BookingNumber,
            [PaymentLinkPlaceholders.CheckIn] = Date(booking.CheckIn),
            [PaymentLinkPlaceholders.CheckOut] = Date(booking.CheckOut),
            [PaymentLinkPlaceholders.Amount] = Euro(amount),
            [PaymentLinkPlaceholders.ValidMinutes] = ValidMinutes(),
        };

    // text of the button in the language of the booking, the rest of the mail comes from the template of that language
    private static readonly IReadOnlyDictionary<string, string> ButtonLabels = new Dictionary<string, string>
    {
        ["en"] = "Pay now",
        ["nl"] = "Nu betalen",
        ["fr"] = "Payer maintenant",
        ["de"] = "Jetzt bezahlen",
        ["it"] = "Paga ora",
        ["pl"] = "Zapłać teraz",
    };

    // only told when it's true, a guest who pays on site or already paid keeps the rooms whatever happens to the link
    private static readonly IReadOnlyDictionary<string, string> RoomsHeldSentences = new Dictionary<string, string>
    {
        ["en"] = "We hold your rooms for you until then.",
        ["nl"] = "Tot dan houden wij uw kamers voor u vast.",
        ["fr"] = "D'ici là, nous gardons vos chambres pour vous.",
        ["de"] = "Bis dahin halten wir Ihre Zimmer für Sie frei.",
        ["it"] = "Fino ad allora teniamo le camere per te.",
        ["pl"] = "Do tego czasu rezerwujemy dla Państwa pokoje.",
    };

    /// <summary>
    /// Sentence of <see cref="PaymentLinkPlaceholders.RoomsHeld"/> for a booking language, english for a language without one.
    /// </summary>
    public static string RoomsHeldSentence(string language)
        => RoomsHeldSentences.GetValueOrDefault(language, RoomsHeldSentences[Rise.Domain.Common.Language.Default]);

    /// <summary>
    /// Text of the pay button for a booking language, english for a language without one.
    /// </summary>
    public static string ButtonLabel(string language)
        => ButtonLabels.GetValueOrDefault(language, ButtonLabels[Rise.Domain.Common.Language.Default]);

    // the url comes from Stripe, still encoded so a quote can't break out of the attribute
    private static string Button(string url, string language)
        => $"<p style='margin:1.5rem 0'><a href='{HtmlEncode(url)}' style='display:inline-block;padding:12px 24px;background:#2c5f8a;color:#fff;text-decoration:none'>{HtmlEncode(ButtonLabel(language))}</a></p>";

    private static string ValidMinutes()
        => ((int)Payment.LinkValidity.TotalMinutes).ToString(CultureInfo.InvariantCulture);

    private static string Date(DateOnly date) => date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    private static string Euro(decimal amount) => $"€{amount.ToString("F2", CultureInfo.InvariantCulture)}";
}
