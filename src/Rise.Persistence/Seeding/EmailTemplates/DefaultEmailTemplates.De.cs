namespace Rise.Persistence.Seeding.EmailTemplates;

public static partial class DefaultEmailTemplates
{
    // German versions, same HTML and placeholders as the English ones

    public const string BookingConfirmationSubjectDe = "Buchungsbestätigung – {BookingNumber}";

    public const string BookingConfirmationBodyDe = @"<!DOCTYPE html>
<html lang=""de"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2 style=""color: #2c5f8a;"">Buchung bestätigt – {BookingNumber}</h2>
  <p>Guten Tag {GuestName},</p>
  <p>Vielen Dank für Ihre Zahlung. Ihre Reservierung ist bestätigt. Hier sind die Details Ihrer Buchung:</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Anreise</th><td style=""padding: 6px 0;"">{CheckIn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Abreise</th><td style=""padding: 6px 0;"">{CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Nächte</th><td style=""padding: 6px 0;"">{Nights}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Erwachsene</th><td style=""padding: 6px 0;"">{Adults}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Gesamtbetrag</th><td style=""padding: 6px 0;"">{TotalAmount}</td></tr>
  </table>

  <h3>Zimmerdetails</h3>
  {RoomsTable}

  {BookingLink}

  <p style=""margin-top: 1.5rem;"">Wir freuen uns darauf, Sie bei uns begrüßen zu dürfen!</p>
  <p>Mit freundlichen Grüßen,<br/><strong>Ihr Rise Hotel Team</strong></p>
</body>
</html>";

    public const string BookingConfirmationPayOnSiteSubjectDe = "Buchungsbestätigung – {BookingNumber}";

    public const string BookingConfirmationPayOnSiteBodyDe = @"<!DOCTYPE html>
<html lang=""de"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2 style=""color: #2c5f8a;"">Buchung bestätigt – {BookingNumber}</h2>
  <p>Guten Tag {GuestName},</p>
  <p>Vielen Dank für Ihre Buchung. Ihre Reservierung ist bestätigt, Sie bezahlen den Gesamtbetrag während Ihres Aufenthalts. Hier sind die Details Ihrer Buchung:</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Anreise</th><td style=""padding: 6px 0;"">{CheckIn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Abreise</th><td style=""padding: 6px 0;"">{CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Nächte</th><td style=""padding: 6px 0;"">{Nights}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Erwachsene</th><td style=""padding: 6px 0;"">{Adults}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Vor Ort zu zahlen</th><td style=""padding: 6px 0;"">{TotalAmount}</td></tr>
  </table>

  <h3>Zimmerdetails</h3>
  {RoomsTable}

  {BookingLink}

  <p style=""margin-top: 1.5rem;"">Wir freuen uns darauf, Sie bei uns begrüßen zu dürfen!</p>
  <p>Mit freundlichen Grüßen,<br/><strong>Ihr Rise Hotel Team</strong></p>
</body>
</html>";

    public const string RefundDecisionSubjectDe = "Ihre Stornierung – {BookingNumber}";

    public const string RefundDecisionBodyDe = @"<!DOCTYPE html>
<html lang=""de"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: Georgia, 'Times New Roman', serif; color: #333; line-height: 1.6;"">
  <h2 style=""color: #2c5f8a; font-weight: normal; letter-spacing: 0.5px;"">Ihre Stornierung – {BookingNumber}</h2>
  <p>Guten Tag {GuestName},</p>
  <p>{CancellationScope} Wir bedauern, Sie an diesen Tagen nicht bei uns begrüßen zu dürfen, und möchten Ihnen das Ergebnis Ihrer Stornierung mitteilen.</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Aufenthalt</th><td style=""padding: 6px 0;"">{CheckIn} – {CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Storniert am</th><td style=""padding: 6px 0;"">{CancelledOn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Grund</th><td style=""padding: 6px 0;"">{CancellationReason}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Gesamte Rückerstattung</th><td style=""padding: 6px 0;""><strong>{TotalRefund}</strong></td></tr>
  </table>

  <h3 style=""font-weight: normal;"">Stornierte Zimmer</h3>
  {RoomsTable}

  <p style=""margin-top: 1.5rem;"">{RefundMessage}</p>
  <p>Bei Fragen antworten Sie einfach auf diese E-Mail, unser Team hilft Ihnen gerne weiter. Wir hoffen, Sie ein anderes Mal im Rise begrüßen zu dürfen.</p>
  <p>Mit herzlichen Grüßen,<br/><strong>Ihr Rise Hotel Team</strong></p>
</body>
</html>";

    public const string BookingCancellationSubjectDe = "Stornierung bestätigt – {BookingNumber}";

    public const string BookingCancellationBodyDe = @"<!DOCTYPE html>
<html lang=""de"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Stornierung bestätigt – {BookingNumber}</h2>
  <p>Guten Tag {GuestName},</p>
  <p>Ihre Stornierung für den Aufenthalt vom {CheckIn} bis {CheckOut} ist bestätigt.</p>

  <h3>Stornierte Zimmer</h3>
  {CancelledRooms}

  <h3>Zimmer, die Sie behalten</h3>
  {RemainingRooms}

  <p>Falls Sie bereits bezahlt haben, prüft das Anwesen Ihre Rückerstattung und setzt sich mit Ihnen in Verbindung.</p>
  <p>Mit freundlichen Grüßen,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";

    public const string PaymentLinkSubjectDe = "Ihr Zahlungslink – {BookingNumber}";

    public const string PaymentLinkBodyDe = @"<!DOCTYPE html>
<html lang=""de"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Ihr Zahlungslink – {BookingNumber}</h2>
  <p>Guten Tag {GuestName},</p>
  <p>Für Ihren Aufenthalt vom {CheckIn} bis {CheckOut} ist noch ein Betrag von <strong>{Amount}</strong> offen.</p>
  <p>Sie können ihn über den folgenden Link sicher online bezahlen.</p>

  {PaymentLink}

  <p>Der Link ist {ValidMinutes} Minuten gültig, danach kann er nicht mehr verwendet werden. {RoomsHeld}</p>
  <p>Mit freundlichen Grüßen,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";

    public const string ReviewRequestSubjectDe = "Wie war Ihr Aufenthalt? – {BookingNumber}";

    public const string ReviewRequestBodyDe = @"<!DOCTYPE html>
<html lang=""de"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Vielen Dank für Ihren Aufenthalt</h2>
  <p>Guten Tag {GuestName},</p>
  <p>Vielen Dank, dass Sie vom {CheckIn} bis zum {CheckOut} unser Gast waren. Wir hoffen, Sie erinnern sich gerne an Ihre Tage bei uns.</p>
  <p>Ihre Meinung ist uns sehr wichtig. Hätten Sie einige Minuten Zeit für eine Bewertung? Sie können sie direkt auf der Seite Ihrer Buchung {BookingNumber} schreiben.</p>

  {ReviewLink}

  <p>Um die Seite zu öffnen, geben Sie die E-Mail-Adresse ein, mit der Sie gebucht haben. Dieser Link ist persönlich, bitte geben Sie ihn nicht weiter.</p>
  <p>Mit freundlichen Grüßen,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";
}
