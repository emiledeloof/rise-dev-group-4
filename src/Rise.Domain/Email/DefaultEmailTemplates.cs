using Ardalis.GuardClauses;
using Rise.Domain.Common;

namespace Rise.Domain.Email;

/// <summary>
/// Default email template contents and constants for domain and persistence seeding.
/// </summary>
public static class DefaultEmailTemplates
{
    public const string BookingConfirmationKey = "BookingConfirmation";
    public const string BookingConfirmationName = "Booking Confirmation";
    public const string BookingConfirmationSubject = "Booking Confirmation – {BookingNumber}";
    public const string BookingConfirmationDescription = "Sent automatically to guests after their payment is confirmed.";

    public const string BookingConfirmationBody = @"<!DOCTYPE html>
<html lang=""en"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2 style=""color: #2c5f8a;"">Booking Confirmed – {BookingNumber}</h2>
  <p>Dear {GuestName},</p>
  <p>Thank you for your payment. Your reservation is confirmed. Here are your booking details:</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Check-in</th><td style=""padding: 6px 0;"">{CheckIn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Check-out</th><td style=""padding: 6px 0;"">{CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Nights</th><td style=""padding: 6px 0;"">{Nights}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Adults</th><td style=""padding: 6px 0;"">{Adults}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Total Amount</th><td style=""padding: 6px 0;"">{TotalAmount}</td></tr>
  </table>

  <h3>Room Details</h3>
  {RoomsTable}

  <p style=""margin-top: 1.5rem;"">We look forward to welcoming you!</p>
  <p>Kind regards,<br/><strong>The Rise Hotel Team</strong></p>
</body>
</html>";

    public const string BookingCancellationKey = "BookingCancellation";
    public const string BookingCancellationName = "Booking Cancellation";
    public const string BookingCancellationSubject = "Cancellation confirmed – {BookingNumber}";
    public const string BookingCancellationDescription = "Sent automatically to guests after they cancel rooms online.";

    // no refund amount on purpose, the admin pays it by hand
    public const string BookingCancellationBody = @"<!DOCTYPE html>
<html lang=""en"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Cancellation confirmed – {BookingNumber}</h2>
  <p>Dear {GuestName},</p>
  <p>Your cancellation for the stay from {CheckIn} to {CheckOut} is confirmed.</p>

  <h3>Cancelled rooms</h3>
  {CancelledRooms}

  <h3>Rooms you keep</h3>
  {RemainingRooms}

  <p>Refunds follow the conditions of your rate. The estate will contact you about it.</p>
  <p>Kind regards,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";

    /// <summary>
    /// Every template of the app, new ones are added here so the seeder picks them up.
    /// </summary>
    public static IReadOnlyList<EmailTemplate> All() =>
    [
        new(BookingConfirmationKey, BookingConfirmationName, BookingConfirmationSubject, BookingConfirmationBody, BookingConfirmationDescription),
        new(BookingCancellationKey, BookingCancellationName, BookingCancellationSubject, BookingCancellationBody, BookingCancellationDescription),
    ];
}
