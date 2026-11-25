using System.Globalization;
using System.Text;
using static System.Net.WebUtility;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// Placeholder values of the booking confirmation template, kept apart from SMTP so it can be tested.
/// </summary>
public static class BookingConfirmationEmailContent
{
    /// <summary>
    /// Values for the HTML body, everything that comes from users is HTML-encoded.
    /// </summary>
    public static IReadOnlyDictionary<string, string> BodyValues(BookingConfirmationEmail email) => new Dictionary<string, string>
    {
        [BookingConfirmationPlaceholders.GuestName] = HtmlEncode(email.GuestName),
        [BookingConfirmationPlaceholders.GuestEmail] = HtmlEncode(email.GuestEmail),
        [BookingConfirmationPlaceholders.BookingNumber] = HtmlEncode(email.BookingNumber),
        [BookingConfirmationPlaceholders.CheckIn] = Date(email.CheckIn),
        [BookingConfirmationPlaceholders.CheckOut] = Date(email.CheckOut),
        [BookingConfirmationPlaceholders.Nights] = Number(email.Nights),
        [BookingConfirmationPlaceholders.Adults] = Number(email.Adults),
        [BookingConfirmationPlaceholders.TotalAmount] = Euro(email.TotalAmount),
        [BookingConfirmationPlaceholders.RoomsTable] = RoomsTable(email),
        [BookingConfirmationPlaceholders.BookingLink] = BookingLink(email.BookingUrl),
    };

    /// <summary>
    /// Values for the subject, plain text so nothing is encoded.
    /// </summary>
    public static IReadOnlyDictionary<string, string> SubjectValues(BookingConfirmationEmail email) => new Dictionary<string, string>
    {
        [BookingConfirmationPlaceholders.GuestName] = email.GuestName,
        [BookingConfirmationPlaceholders.GuestEmail] = email.GuestEmail,
        [BookingConfirmationPlaceholders.BookingNumber] = email.BookingNumber,
        [BookingConfirmationPlaceholders.CheckIn] = Date(email.CheckIn),
        [BookingConfirmationPlaceholders.CheckOut] = Date(email.CheckOut),
        [BookingConfirmationPlaceholders.Nights] = Number(email.Nights),
        [BookingConfirmationPlaceholders.Adults] = Number(email.Adults),
        [BookingConfirmationPlaceholders.TotalAmount] = Euro(email.TotalAmount),
    };

    /// <summary>
    /// rooms, extras, discount and total, the same table the hardcoded email had
    /// </summary>
    private static string RoomsTable(BookingConfirmationEmail email)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<table style='border-collapse:collapse;width:100%;max-width:600px'>");
        sb.AppendLine("<thead><tr style='background:#2c5f8a;color:#fff'>");
        sb.AppendLine("<th style='padding:8px;text-align:left'>Room</th>");
        sb.AppendLine("<th style='padding:8px;text-align:left'>Rate</th>");
        sb.AppendLine("<th style='padding:8px;text-align:right'>Per night</th>");
        sb.AppendLine("<th style='padding:8px;text-align:right'>Total</th>");
        sb.AppendLine("</tr></thead><tbody>");

        foreach (var room in email.Rooms)
        {
            sb.AppendLine("<tr style='border-bottom:1px solid #ddd'>");
            sb.AppendLine($"<td style='padding:8px'>{HtmlEncode(room.RoomNumber)} – {HtmlEncode(room.RoomName)}</td>");
            sb.AppendLine($"<td style='padding:8px'>{HtmlEncode(room.RateName)}</td>");
            sb.AppendLine($"<td style='padding:8px;text-align:right'>{Euro(room.PricePerNight)}</td>");
            sb.AppendLine($"<td style='padding:8px;text-align:right'>{Euro(room.Total)}</td>");
            sb.AppendLine("</tr>");
        }

        foreach (var extra in email.Extras)
        {
            sb.AppendLine("<tr style='border-bottom:1px solid #ddd'>");
            sb.AppendLine($"<td colspan='2' style='padding:8px'>{HtmlEncode(extra.Description)} × {Number(extra.Quantity)}</td>");
            sb.AppendLine($"<td style='padding:8px;text-align:right'>{Euro(extra.UnitPrice)}</td>");
            sb.AppendLine($"<td style='padding:8px;text-align:right'>{Euro(extra.Total)}</td>");
            sb.AppendLine("</tr>");
        }

        if (email.Discount > 0)
        {
            sb.AppendLine("<tr style='border-bottom:1px solid #ddd'>");
            sb.AppendLine("<td colspan='3' style='padding:8px;text-align:right'>Discount</td>");
            sb.AppendLine($"<td style='padding:8px;text-align:right'>−{Euro(email.Discount)}</td>");
            sb.AppendLine("</tr>");
        }

        sb.AppendLine("<tr style='font-weight:bold;background:#f5f5f5'>");
        sb.AppendLine("<td colspan='3' style='padding:8px;text-align:right'>Total</td>");
        sb.AppendLine($"<td style='padding:8px;text-align:right'>{Euro(email.TotalAmount)}</td>");
        sb.AppendLine("</tr></tbody></table>");
        return sb.ToString();
    }

    /// <summary>
    /// button to the guest booking page, empty without a url so the placeholder disappears
    /// </summary>
    private static string BookingLink(string? url)
    {
        if (url is null)
            return string.Empty;

        return $"<p style='margin-top:1.5rem'><a href='{HtmlEncode(url)}' style='display:inline-block;padding:12px 24px;background:#2c5f8a;color:#fff;text-decoration:none'>View your booking</a></p>"
            + "<p>To open it, enter the email address you booked with. This link is personal, please don't share it.</p>";
    }

    private static string Date(DateOnly date) => date.ToString("D", CultureInfo.InvariantCulture);

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Euro(decimal amount) => $"€{amount.ToString("F2", CultureInfo.InvariantCulture)}";
}
