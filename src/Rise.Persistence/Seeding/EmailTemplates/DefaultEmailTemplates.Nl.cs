namespace Rise.Persistence.Seeding.EmailTemplates;

public static partial class DefaultEmailTemplates
{
    // Dutch versions, same HTML and placeholders as the English ones

    public const string BookingConfirmationSubjectNl = "Bevestiging van uw boeking – {BookingNumber}";

    public const string BookingConfirmationBodyNl = @"<!DOCTYPE html>
<html lang=""nl"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2 style=""color: #2c5f8a;"">Boeking bevestigd – {BookingNumber}</h2>
  <p>Beste {GuestName},</p>
  <p>Hartelijk dank voor uw betaling. Uw reservering is bevestigd. Hieronder vindt u de gegevens van uw boeking:</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Inchecken</th><td style=""padding: 6px 0;"">{CheckIn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Uitchecken</th><td style=""padding: 6px 0;"">{CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Nachten</th><td style=""padding: 6px 0;"">{Nights}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Volwassenen</th><td style=""padding: 6px 0;"">{Adults}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Totaalbedrag</th><td style=""padding: 6px 0;"">{TotalAmount}</td></tr>
  </table>

  <h3>Kamergegevens</h3>
  {RoomsTable}

  {BookingLink}

  <p style=""margin-top: 1.5rem;"">Wij kijken ernaar uit u te verwelkomen!</p>
  <p>Met vriendelijke groet,<br/><strong>Het team van Rise Hotel</strong></p>
</body>
</html>";

    public const string BookingConfirmationPayOnSiteSubjectNl = "Bevestiging van uw boeking – {BookingNumber}";

    public const string BookingConfirmationPayOnSiteBodyNl = @"<!DOCTYPE html>
<html lang=""nl"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2 style=""color: #2c5f8a;"">Boeking bevestigd – {BookingNumber}</h2>
  <p>Beste {GuestName},</p>
  <p>Hartelijk dank voor uw boeking. Uw reservering is bevestigd, u betaalt het totaalbedrag tijdens uw verblijf. Hieronder vindt u de gegevens van uw boeking:</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Inchecken</th><td style=""padding: 6px 0;"">{CheckIn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Uitchecken</th><td style=""padding: 6px 0;"">{CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Nachten</th><td style=""padding: 6px 0;"">{Nights}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Volwassenen</th><td style=""padding: 6px 0;"">{Adults}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Te betalen ter plaatse</th><td style=""padding: 6px 0;"">{TotalAmount}</td></tr>
  </table>

  <h3>Kamergegevens</h3>
  {RoomsTable}

  {BookingLink}

  <p style=""margin-top: 1.5rem;"">Wij kijken ernaar uit u te verwelkomen!</p>
  <p>Met vriendelijke groet,<br/><strong>Het team van Rise Hotel</strong></p>
</body>
</html>";

    public const string RefundDecisionSubjectNl = "Uw annulering – {BookingNumber}";

    public const string RefundDecisionBodyNl = @"<!DOCTYPE html>
<html lang=""nl"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: Georgia, 'Times New Roman', serif; color: #333; line-height: 1.6;"">
  <h2 style=""color: #2c5f8a; font-weight: normal; letter-spacing: 0.5px;"">Uw annulering – {BookingNumber}</h2>
  <p>Beste {GuestName},</p>
  <p>{CancellationScope} Het spijt ons dat wij u op deze data niet mogen verwelkomen. Graag laten wij u weten wat de uitkomst van uw annulering is.</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Verblijf</th><td style=""padding: 6px 0;"">{CheckIn} – {CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Geannuleerd op</th><td style=""padding: 6px 0;"">{CancelledOn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Reden</th><td style=""padding: 6px 0;"">{CancellationReason}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Totale terugbetaling</th><td style=""padding: 6px 0;""><strong>{TotalRefund}</strong></td></tr>
  </table>

  <h3 style=""font-weight: normal;"">Geannuleerde kamers</h3>
  {RoomsTable}

  <p style=""margin-top: 1.5rem;"">{RefundMessage}</p>
  <p>Heeft u nog vragen? Beantwoord dan gewoon deze e-mail, ons team helpt u graag verder. Wij hopen u een andere keer in Rise te mogen verwelkomen.</p>
  <p>Met onze hartelijke groeten,<br/><strong>Het team van Rise Hotel</strong></p>
</body>
</html>";

    public const string BookingCancellationSubjectNl = "Annulering bevestigd – {BookingNumber}";

    public const string BookingCancellationBodyNl = @"<!DOCTYPE html>
<html lang=""nl"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Annulering bevestigd – {BookingNumber}</h2>
  <p>Beste {GuestName},</p>
  <p>Uw annulering voor het verblijf van {CheckIn} tot {CheckOut} is bevestigd.</p>

  <h3>Geannuleerde kamers</h3>
  {CancelledRooms}

  <h3>Kamers die u behoudt</h3>
  {RemainingRooms}

  <p>Heeft u al betaald? Dan bekijkt het domein uw terugbetaling en neemt het daarover contact met u op.</p>
  <p>Met vriendelijke groet,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";

    public const string PaymentLinkSubjectNl = "Uw betaallink – {BookingNumber}";

    public const string PaymentLinkBodyNl = @"<!DOCTYPE html>
<html lang=""nl"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Uw betaallink – {BookingNumber}</h2>
  <p>Beste {GuestName},</p>
  <p>Voor uw verblijf van {CheckIn} tot {CheckOut} staat nog een bedrag van <strong>{Amount}</strong> open.</p>
  <p>U kunt het veilig online betalen via de onderstaande link.</p>

  {PaymentLink}

  <p>De link is {ValidMinutes} minuten geldig, daarna kan hij niet meer gebruikt worden. {RoomsHeld}</p>
  <p>Met vriendelijke groet,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";

    public const string ReviewRequestSubjectNl = "Hoe was uw verblijf? – {BookingNumber}";

    public const string ReviewRequestBodyNl = @"<!DOCTYPE html>
<html lang=""nl"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Bedankt voor uw verblijf</h2>
  <p>Beste {GuestName},</p>
  <p>Hartelijk dank dat u van {CheckIn} tot {CheckOut} onze gast was. Wij hopen dat u met plezier terugdenkt aan uw dagen bij ons.</p>
  <p>Uw ervaring betekent veel voor ons. Wilt u enkele minuten nemen om een beoordeling te schrijven? Dat kan rechtstreeks op de pagina van uw boeking {BookingNumber}.</p>

  {ReviewLink}

  <p>Om de pagina te openen, vult u het e-mailadres in waarmee u geboekt heeft. Deze link is persoonlijk, deel hem niet.</p>
  <p>Met vriendelijke groet,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";
}
