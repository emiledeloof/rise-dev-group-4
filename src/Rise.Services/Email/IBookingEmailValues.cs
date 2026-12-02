using Rise.Domain.Bookings;

namespace Rise.Services.Email;

/// <summary>
/// Fills the placeholders of one email template from a booking, so the admin can send a test email of it.
/// ! every template needs one, register it in <see cref="ServiceCollectionExtensions"/>
/// </summary>
public interface IBookingEmailValues
{
    /// <summary>
    /// key of the template, eg <see cref="Rise.Shared.Email.EmailTemplateKeys.BookingConfirmation"/>
    /// </summary>
    string TemplateKey { get; }

    /// <param name="booking">booking with its guest, bill lines, rooms and room types loaded</param>
    EmailValues Build(Booking booking);
}

/// <summary>
/// Placeholder values for the subject (plain text) and the body (already HTML-encoded),
/// as <see cref="StoredEmailTemplateRenderer"/> expects them.
/// </summary>
public sealed record EmailValues(IReadOnlyDictionary<string, string> Subject, IReadOnlyDictionary<string, string> Body);

internal static class BookingEmailSamples
{
    public const string SampleReason = "Sample reason (test email)";

    /// <summary>
    /// rooms of the last cancellation of the booking, empty when nothing was cancelled
    /// </summary>
    public static IReadOnlyList<BookingRoom> LastCancellation(Booking booking)
    {
        var cancelled = booking.Rooms.Where(x => !x.IsDeleted && x.IsCancelled).ToList();
        if (cancelled.Count == 0)
            return [];

        var last = cancelled.Max(x => x.CancelledAt);
        return cancelled.Where(x => x.CancelledAt == last).ToList();
    }
}
