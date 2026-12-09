namespace Rise.Persistence.Seeding.EmailTemplates;

public static partial class DefaultEmailTemplates
{
    // Italian versions, same HTML and placeholders as the English ones

    public const string BookingConfirmationSubjectIt = "Conferma della prenotazione – {BookingNumber}";

    public const string BookingConfirmationBodyIt = @"<!DOCTYPE html>
<html lang=""it"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2 style=""color: #2c5f8a;"">Prenotazione confermata – {BookingNumber}</h2>
  <p>Gentile {GuestName},</p>
  <p>La ringraziamo per il pagamento. La Sua prenotazione è confermata. Ecco i dettagli della Sua prenotazione:</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Check-in</th><td style=""padding: 6px 0;"">{CheckIn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Check-out</th><td style=""padding: 6px 0;"">{CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Notti</th><td style=""padding: 6px 0;"">{Nights}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Adulti</th><td style=""padding: 6px 0;"">{Adults}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Importo totale</th><td style=""padding: 6px 0;"">{TotalAmount}</td></tr>
  </table>

  <h3>Dettagli delle camere</h3>
  {RoomsTable}

  {BookingLink}

  <p style=""margin-top: 1.5rem;"">Non vediamo l'ora di darLe il benvenuto!</p>
  <p>Cordiali saluti,<br/><strong>Il team del Rise Hotel</strong></p>
</body>
</html>";

    public const string BookingConfirmationPayOnSiteSubjectIt = "Conferma della prenotazione – {BookingNumber}";

    public const string BookingConfirmationPayOnSiteBodyIt = @"<!DOCTYPE html>
<html lang=""it"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2 style=""color: #2c5f8a;"">Prenotazione confermata – {BookingNumber}</h2>
  <p>Gentile {GuestName},</p>
  <p>La ringraziamo per la prenotazione. La Sua prenotazione è confermata, l'importo totale si paga durante il soggiorno. Ecco i dettagli della Sua prenotazione:</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Check-in</th><td style=""padding: 6px 0;"">{CheckIn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Check-out</th><td style=""padding: 6px 0;"">{CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Notti</th><td style=""padding: 6px 0;"">{Nights}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Adulti</th><td style=""padding: 6px 0;"">{Adults}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Importo da pagare in loco</th><td style=""padding: 6px 0;"">{TotalAmount}</td></tr>
  </table>

  <h3>Dettagli delle camere</h3>
  {RoomsTable}

  {BookingLink}

  <p style=""margin-top: 1.5rem;"">Non vediamo l'ora di darLe il benvenuto!</p>
  <p>Cordiali saluti,<br/><strong>Il team del Rise Hotel</strong></p>
</body>
</html>";

    public const string RefundDecisionSubjectIt = "La Sua cancellazione – {BookingNumber}";

    public const string RefundDecisionBodyIt = @"<!DOCTYPE html>
<html lang=""it"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: Georgia, 'Times New Roman', serif; color: #333; line-height: 1.6;"">
  <h2 style=""color: #2c5f8a; font-weight: normal; letter-spacing: 0.5px;"">La Sua cancellazione – {BookingNumber}</h2>
  <p>Gentile {GuestName},</p>
  <p>{CancellationScope} Ci dispiace non avere il piacere di accoglierLa in queste date e desideriamo comunicarLe l'esito della Sua cancellazione.</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Soggiorno</th><td style=""padding: 6px 0;"">{CheckIn} – {CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Cancellato il</th><td style=""padding: 6px 0;"">{CancelledOn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Motivo</th><td style=""padding: 6px 0;"">{CancellationReason}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Rimborso totale</th><td style=""padding: 6px 0;""><strong>{TotalRefund}</strong></td></tr>
  </table>

  <h3 style=""font-weight: normal;"">Camere cancellate</h3>
  {RoomsTable}

  <p style=""margin-top: 1.5rem;"">{RefundMessage}</p>
  <p>Per qualsiasi domanda, risponda semplicemente a questa e-mail: il nostro team sarà lieto di aiutarLa. Speriamo di poterLa accogliere al Rise in un'altra occasione.</p>
  <p>Con i nostri più cordiali saluti,<br/><strong>Il team del Rise Hotel</strong></p>
</body>
</html>";

    public const string BookingCancellationSubjectIt = "Cancellazione confermata – {BookingNumber}";

    public const string BookingCancellationBodyIt = @"<!DOCTYPE html>
<html lang=""it"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Cancellazione confermata – {BookingNumber}</h2>
  <p>Gentile {GuestName},</p>
  <p>La Sua cancellazione per il soggiorno dal {CheckIn} al {CheckOut} è confermata.</p>

  <h3>Camere cancellate</h3>
  {CancelledRooms}

  <h3>Camere che mantiene</h3>
  {RemainingRooms}

  <p>Se ha già pagato, la tenuta esaminerà il Suo rimborso e La contatterà in merito.</p>
  <p>Cordiali saluti,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";

    public const string PaymentLinkSubjectIt = "Il tuo link di pagamento – {BookingNumber}";

    public const string PaymentLinkBodyIt = @"<!DOCTYPE html>
<html lang=""it"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Il tuo link di pagamento – {BookingNumber}</h2>
  <p>Gentile {GuestName},</p>
  <p>Per il soggiorno dal {CheckIn} al {CheckOut} resta da pagare un importo di <strong>{Amount}</strong>.</p>
  <p>Puoi pagarlo online in modo sicuro tramite il link qui sotto.</p>

  {PaymentLink}

  <p>Il link è valido {ValidMinutes} minuti, dopodiché non potrà più essere usato. {RoomsHeld}</p>
  <p>Cordiali saluti,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";

    public const string ReviewRequestSubjectIt = "Com’è stato il suo soggiorno? – {BookingNumber}";

    public const string ReviewRequestBodyIt = @"<!DOCTYPE html>
<html lang=""it"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Grazie per il suo soggiorno</h2>
  <p>Gentile {GuestName},</p>
  <p>Grazie per essere stato nostro ospite dal {CheckIn} al {CheckOut}. Speriamo che conservi un bellissimo ricordo dei giorni trascorsi con noi.</p>
  <p>La sua opinione è preziosa per noi. Avrebbe qualche minuto per lasciare una recensione? Può farlo direttamente sulla pagina della sua prenotazione {BookingNumber}.</p>

  {ReviewLink}

  <p>Per aprire la pagina, inserisca l’indirizzo e-mail con cui ha prenotato. Questo link è personale, la preghiamo di non condividerlo.</p>
  <p>Cordiali saluti,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";
}
