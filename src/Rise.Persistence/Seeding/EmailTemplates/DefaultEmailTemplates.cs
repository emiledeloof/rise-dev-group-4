using Rise.Domain.Email;

namespace Rise.Persistence.Seeding.EmailTemplates;

/// <summary>
/// Seed data: the default email templates the DbSeeder adds, and the fallback when a template is missing in the database.
/// English is here, the other languages are in the DefaultEmailTemplates.{Language}.cs files.
/// </summary>
public static partial class DefaultEmailTemplates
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

  {BookingLink}

  <p style=""margin-top: 1.5rem;"">We look forward to welcoming you!</p>
  <p>Kind regards,<br/><strong>The Rise Hotel Team</strong></p>
</body>
</html>";
    public const string BookingConfirmationPayOnSiteKey = "BookingConfirmationPayOnSite";
    public const string BookingConfirmationPayOnSiteName = "Booking Confirmation – Pay on Site";
    public const string BookingConfirmationPayOnSiteSubject = "Booking Confirmation – {BookingNumber}";
    public const string BookingConfirmationPayOnSiteDescription = "Sent automatically to guests who book online and pay during their stay.";

    public const string BookingConfirmationPayOnSiteBody = @"<!DOCTYPE html>
<html lang=""en"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2 style=""color: #2c5f8a;"">Booking Confirmed – {BookingNumber}</h2>
  <p>Dear {GuestName},</p>
  <p>Thank you for your booking. Your reservation is confirmed, you pay the total amount during your stay. Here are your booking details:</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Check-in</th><td style=""padding: 6px 0;"">{CheckIn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Check-out</th><td style=""padding: 6px 0;"">{CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Nights</th><td style=""padding: 6px 0;"">{Nights}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Adults</th><td style=""padding: 6px 0;"">{Adults}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Amount to pay on site</th><td style=""padding: 6px 0;"">{TotalAmount}</td></tr>
  </table>

  <h3>Room Details</h3>
  {RoomsTable}

  {BookingLink}

  <p style=""margin-top: 1.5rem;"">We look forward to welcoming you!</p>
  <p>Kind regards,<br/><strong>The Rise Hotel Team</strong></p>
</body>
</html>";

    public const string RefundDecisionKey = "RefundDecision";
    public const string RefundDecisionName = "Refund Decision";
    public const string RefundDecisionSubject = "Your cancellation – {BookingNumber}";
    public const string RefundDecisionDescription = "Sent to guests when the admin cancels rooms, with the refund decision.";

    public const string RefundDecisionBody = @"<!DOCTYPE html>
<html lang=""en"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: Georgia, 'Times New Roman', serif; color: #333; line-height: 1.6;"">
  <h2 style=""color: #2c5f8a; font-weight: normal; letter-spacing: 0.5px;"">Your Cancellation – {BookingNumber}</h2>
  <p>Dear {GuestName},</p>
  <p>{CancellationScope} We are sorry we will not have the pleasure of welcoming you on these dates, and we would like to tell you the outcome of your cancellation.</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Stay</th><td style=""padding: 6px 0;"">{CheckIn} – {CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Cancelled on</th><td style=""padding: 6px 0;"">{CancelledOn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Reason</th><td style=""padding: 6px 0;"">{CancellationReason}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Total refund</th><td style=""padding: 6px 0;""><strong>{TotalRefund}</strong></td></tr>
  </table>

  <h3 style=""font-weight: normal;"">Cancelled Rooms</h3>
  {RoomsTable}

  <p style=""margin-top: 1.5rem;"">{RefundMessage}</p>
  <p>Should you have any questions, simply reply to this email, our team will be delighted to assist you. We hope to welcome you at Rise another time.</p>
  <p>With our warmest regards,<br/><strong>The Rise Hotel Team</strong></p>
</body>
</html>";

    public const string BookingCancellationKey = "BookingCancellation";
    public const string BookingCancellationName = "Booking Cancellation";
    public const string BookingCancellationSubject = "Cancellation confirmed – {BookingNumber}";
    public const string BookingCancellationDescription = "Sent automatically to guests after they cancel rooms online.";

    // no refund amount on purpose, the admin still has to decide it and pays it by hand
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

  <p>If you already paid, the estate will review your refund and contact you about it.</p>
  <p>Kind regards,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";


    public const string PaymentLinkKey = "PaymentLink";
    public const string PaymentLinkName = "Payment Link";
    public const string PaymentLinkSubject = "Your payment link – {BookingNumber}";
    public const string PaymentLinkDescription = "Sent when the admin e-mails a Stripe payment link from the bill, the rooms are held while the link is valid.";

    public const string PaymentLinkBody = @"<!DOCTYPE html>
<html lang=""en"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Your payment link – {BookingNumber}</h2>
  <p>Dear {GuestName},</p>
  <p>For your stay from {CheckIn} to {CheckOut}, an amount of <strong>{Amount}</strong> is still open.</p>
  <p>You can pay it securely online with the link below.</p>

  {PaymentLink}

  <p>The link is valid for {ValidMinutes} minutes, afterwards it can no longer be used. {RoomsHeld}</p>
  <p>Kind regards,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";

    public const string ReviewRequestKey = "ReviewRequest";
    public const string ReviewRequestName = "Review Request";
    public const string ReviewRequestSubject = "How was your stay? – {BookingNumber}";
    public const string ReviewRequestDescription = "Sent automatically to guests the day after their stay, once the bill is settled, with a link to review it.";

    // ! keep {ReviewLink}, saving the template without it is refused, it is the only way to the review form
    public const string ReviewRequestBody = @"<!DOCTYPE html>
<html lang=""en"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Thank you for staying with us</h2>
  <p>Dear {GuestName},</p>
  <p>Thank you for being our guest from {CheckIn} to {CheckOut}. We hope you are taking home wonderful memories of your days with us.</p>
  <p>Your experience means a great deal to us. Would you take a few minutes to share it? You can write your review directly on the page of your booking {BookingNumber}.</p>

  {ReviewLink}

  <p>To open the page, enter the email address you booked with. This link is personal, please don't share it.</p>
  <p>Kind regards,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";

    /// <summary>
    /// Every template of the app in every language, new ones are added here so the seeder picks them up.
    /// </summary>
    public static IReadOnlyList<EmailTemplate> All() =>
    [
        Template(BookingConfirmationKey, BookingConfirmationName, BookingConfirmationSubject, BookingConfirmationBody, BookingConfirmationDescription,
            ("nl", BookingConfirmationSubjectNl, BookingConfirmationBodyNl),
            ("fr", BookingConfirmationSubjectFr, BookingConfirmationBodyFr),
            ("de", BookingConfirmationSubjectDe, BookingConfirmationBodyDe),
            ("it", BookingConfirmationSubjectIt, BookingConfirmationBodyIt),
            ("pl", BookingConfirmationSubjectPl, BookingConfirmationBodyPl)),
        Template(BookingConfirmationPayOnSiteKey, BookingConfirmationPayOnSiteName, BookingConfirmationPayOnSiteSubject, BookingConfirmationPayOnSiteBody, BookingConfirmationPayOnSiteDescription,
            ("nl", BookingConfirmationPayOnSiteSubjectNl, BookingConfirmationPayOnSiteBodyNl),
            ("fr", BookingConfirmationPayOnSiteSubjectFr, BookingConfirmationPayOnSiteBodyFr),
            ("de", BookingConfirmationPayOnSiteSubjectDe, BookingConfirmationPayOnSiteBodyDe),
            ("it", BookingConfirmationPayOnSiteSubjectIt, BookingConfirmationPayOnSiteBodyIt),
            ("pl", BookingConfirmationPayOnSiteSubjectPl, BookingConfirmationPayOnSiteBodyPl)),
        Template(RefundDecisionKey, RefundDecisionName, RefundDecisionSubject, RefundDecisionBody, RefundDecisionDescription,
            ("nl", RefundDecisionSubjectNl, RefundDecisionBodyNl),
            ("fr", RefundDecisionSubjectFr, RefundDecisionBodyFr),
            ("de", RefundDecisionSubjectDe, RefundDecisionBodyDe),
            ("it", RefundDecisionSubjectIt, RefundDecisionBodyIt),
            ("pl", RefundDecisionSubjectPl, RefundDecisionBodyPl)),
        Template(BookingCancellationKey, BookingCancellationName, BookingCancellationSubject, BookingCancellationBody, BookingCancellationDescription,
            ("nl", BookingCancellationSubjectNl, BookingCancellationBodyNl),
            ("fr", BookingCancellationSubjectFr, BookingCancellationBodyFr),
            ("de", BookingCancellationSubjectDe, BookingCancellationBodyDe),
            ("it", BookingCancellationSubjectIt, BookingCancellationBodyIt),
            ("pl", BookingCancellationSubjectPl, BookingCancellationBodyPl)),
        Template(PaymentLinkKey, PaymentLinkName, PaymentLinkSubject, PaymentLinkBody, PaymentLinkDescription,
            ("nl", PaymentLinkSubjectNl, PaymentLinkBodyNl),
            ("fr", PaymentLinkSubjectFr, PaymentLinkBodyFr),
            ("de", PaymentLinkSubjectDe, PaymentLinkBodyDe),
            ("it", PaymentLinkSubjectIt, PaymentLinkBodyIt),
            ("pl", PaymentLinkSubjectPl, PaymentLinkBodyPl)),
        Template(ReviewRequestKey, ReviewRequestName, ReviewRequestSubject, ReviewRequestBody, ReviewRequestDescription,
            ("nl", ReviewRequestSubjectNl, ReviewRequestBodyNl),
            ("fr", ReviewRequestSubjectFr, ReviewRequestBodyFr),
            ("de", ReviewRequestSubjectDe, ReviewRequestBodyDe),
            ("it", ReviewRequestSubjectIt, ReviewRequestBodyIt),
            ("pl", ReviewRequestSubjectPl, ReviewRequestBodyPl)),
    ];

    private static EmailTemplate Template(
        string key, string name, string subject, string body, string description,
        params (string Language, string Subject, string Body)[] translations)
    {
        var template = new EmailTemplate(key, name, subject, body, description);
        foreach (var translation in translations)
            template.SetTranslation(translation.Language, translation.Subject, translation.Body);
        return template;
    }
}
