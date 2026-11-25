using System.Globalization;
using System.Text;
using static System.Net.WebUtility;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// Placeholder values of the refund decision template, kept apart from SMTP so it can be tested.
/// </summary>
public static class RefundDecisionEmailContent
{
    /// <summary>
    /// Values for the HTML body, everything that comes from users is HTML-encoded.
    /// </summary>
    public static IReadOnlyDictionary<string, string> BodyValues(RefundDecisionEmail email) => new Dictionary<string, string>
    {
        [RefundDecisionPlaceholders.GuestName] = HtmlEncode(email.GuestName),
        [RefundDecisionPlaceholders.BookingNumber] = HtmlEncode(email.BookingNumber),
        [RefundDecisionPlaceholders.CheckIn] = Date(email.CheckIn),
        [RefundDecisionPlaceholders.CheckOut] = Date(email.CheckOut),
        [RefundDecisionPlaceholders.CancelledOn] = Date(DateOnly.FromDateTime(email.CancelledAt)),
        [RefundDecisionPlaceholders.CancellationReason] = HtmlEncode(email.Reason),
        [RefundDecisionPlaceholders.CancellationScope] = Scope(email),
        [RefundDecisionPlaceholders.TotalRefund] = Euro(email.TotalRefund),
        [RefundDecisionPlaceholders.RefundMessage] = RefundMessage(email),
        [RefundDecisionPlaceholders.RoomsTable] = RoomsTable(email),
    };

    /// <summary>
    /// Values for the subject, plain text so nothing is encoded.
    /// </summary>
    public static IReadOnlyDictionary<string, string> SubjectValues(RefundDecisionEmail email) => new Dictionary<string, string>
    {
        [RefundDecisionPlaceholders.GuestName] = email.GuestName,
        [RefundDecisionPlaceholders.BookingNumber] = email.BookingNumber,
        [RefundDecisionPlaceholders.CheckIn] = Date(email.CheckIn),
        [RefundDecisionPlaceholders.CheckOut] = Date(email.CheckOut),
        [RefundDecisionPlaceholders.CancelledOn] = Date(DateOnly.FromDateTime(email.CancelledAt)),
        [RefundDecisionPlaceholders.CancellationReason] = email.Reason,
        [RefundDecisionPlaceholders.TotalRefund] = Euro(email.TotalRefund),
    };

    private static string Scope(RefundDecisionEmail email)
    {
        if (email.RemainingRoomCount == 0)
            return "Your booking has been cancelled.";

        var cancelled = email.Rooms.Count;
        var total = cancelled + email.RemainingRoomCount;
        return cancelled == 1
            ? $"1 of the {total} rooms of your booking has been cancelled, the other rooms remain reserved for you."
            : $"{cancelled} of the {total} rooms of your booking have been cancelled, the other rooms remain reserved for you.";
    }

    private static string RefundMessage(RefundDecisionEmail email) => email.TotalRefund > 0
        ? $"A refund of <strong>{Euro(email.TotalRefund)}</strong> will be paid back to your original payment method. Please allow a few business days for it to appear on your statement."
        : "In line with the cancellation policy of your rate, no refund is due for this cancellation.";

    private static string RoomsTable(RefundDecisionEmail email)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<table style='border-collapse:collapse;width:100%;max-width:600px'>");
        sb.AppendLine("<thead><tr style='background:#2c5f8a;color:#fff'>");
        sb.AppendLine("<th style='padding:8px;text-align:left'>Room</th>");
        sb.AppendLine("<th style='padding:8px;text-align:left'>Rate</th>");
        sb.AppendLine("<th style='padding:8px;text-align:right'>Refund</th>");
        sb.AppendLine("</tr></thead><tbody>");

        foreach (var room in email.Rooms)
        {
            sb.AppendLine("<tr style='border-bottom:1px solid #ddd'>");
            sb.AppendLine($"<td style='padding:8px'>{HtmlEncode(room.RoomNumber)} – {HtmlEncode(room.RoomName)}</td>");
            sb.AppendLine($"<td style='padding:8px'>{(room.IsRefundable ? "Refundable" : "Non-refundable")}</td>");
            sb.AppendLine($"<td style='padding:8px;text-align:right'>{(room.RefundAmount > 0 ? Euro(room.RefundAmount) : "No refund")}</td>");
            sb.AppendLine("</tr>");
        }

        sb.AppendLine("<tr style='font-weight:bold;background:#f5f5f5'>");
        sb.AppendLine("<td colspan='2' style='padding:8px;text-align:right'>Total refund</td>");
        sb.AppendLine($"<td style='padding:8px;text-align:right'>{Euro(email.TotalRefund)}</td>");
        sb.AppendLine("</tr></tbody></table>");
        return sb.ToString();
    }

    private static string Date(DateOnly date) => date.ToString("D", CultureInfo.InvariantCulture);

    private static string Euro(decimal amount) => $"€{amount.ToString("F2", CultureInfo.InvariantCulture)}";
}
