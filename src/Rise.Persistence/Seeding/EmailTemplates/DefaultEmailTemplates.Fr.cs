namespace Rise.Persistence.Seeding.EmailTemplates;

public static partial class DefaultEmailTemplates
{
    // French versions, same HTML and placeholders as the English ones

    public const string BookingConfirmationSubjectFr = "Confirmation de votre réservation – {BookingNumber}";

    public const string BookingConfirmationBodyFr = @"<!DOCTYPE html>
<html lang=""fr"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2 style=""color: #2c5f8a;"">Réservation confirmée – {BookingNumber}</h2>
  <p>Bonjour {GuestName},</p>
  <p>Nous vous remercions pour votre paiement. Votre réservation est confirmée. Voici le détail de votre réservation :</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Arrivée</th><td style=""padding: 6px 0;"">{CheckIn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Départ</th><td style=""padding: 6px 0;"">{CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Nuits</th><td style=""padding: 6px 0;"">{Nights}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Adultes</th><td style=""padding: 6px 0;"">{Adults}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Montant total</th><td style=""padding: 6px 0;"">{TotalAmount}</td></tr>
  </table>

  <h3>Détail des chambres</h3>
  {RoomsTable}

  {BookingLink}

  <p style=""margin-top: 1.5rem;"">Nous nous réjouissons de vous accueillir !</p>
  <p>Bien cordialement,<br/><strong>L'équipe du Rise Hotel</strong></p>
</body>
</html>";

    public const string BookingConfirmationPayOnSiteSubjectFr = "Confirmation de votre réservation – {BookingNumber}";

    public const string BookingConfirmationPayOnSiteBodyFr = @"<!DOCTYPE html>
<html lang=""fr"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2 style=""color: #2c5f8a;"">Réservation confirmée – {BookingNumber}</h2>
  <p>Bonjour {GuestName},</p>
  <p>Nous vous remercions pour votre réservation. Celle-ci est confirmée, vous réglerez le montant total pendant votre séjour. Voici le détail de votre réservation :</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Arrivée</th><td style=""padding: 6px 0;"">{CheckIn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Départ</th><td style=""padding: 6px 0;"">{CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Nuits</th><td style=""padding: 6px 0;"">{Nights}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Adultes</th><td style=""padding: 6px 0;"">{Adults}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Montant à régler sur place</th><td style=""padding: 6px 0;"">{TotalAmount}</td></tr>
  </table>

  <h3>Détail des chambres</h3>
  {RoomsTable}

  {BookingLink}

  <p style=""margin-top: 1.5rem;"">Nous nous réjouissons de vous accueillir !</p>
  <p>Bien cordialement,<br/><strong>L'équipe du Rise Hotel</strong></p>
</body>
</html>";

    public const string RefundDecisionSubjectFr = "Votre annulation – {BookingNumber}";

    public const string RefundDecisionBodyFr = @"<!DOCTYPE html>
<html lang=""fr"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: Georgia, 'Times New Roman', serif; color: #333; line-height: 1.6;"">
  <h2 style=""color: #2c5f8a; font-weight: normal; letter-spacing: 0.5px;"">Votre annulation – {BookingNumber}</h2>
  <p>Bonjour {GuestName},</p>
  <p>{CancellationScope} Nous regrettons de ne pas avoir le plaisir de vous accueillir à ces dates et souhaitons vous informer de l'issue de votre annulation.</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Séjour</th><td style=""padding: 6px 0;"">{CheckIn} – {CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Annulé le</th><td style=""padding: 6px 0;"">{CancelledOn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Motif</th><td style=""padding: 6px 0;"">{CancellationReason}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Remboursement total</th><td style=""padding: 6px 0;""><strong>{TotalRefund}</strong></td></tr>
  </table>

  <h3 style=""font-weight: normal;"">Chambres annulées</h3>
  {RoomsTable}

  <p style=""margin-top: 1.5rem;"">{RefundMessage}</p>
  <p>Pour toute question, il vous suffit de répondre à cet e-mail, notre équipe se fera un plaisir de vous aider. Nous espérons vous accueillir au Rise une prochaine fois.</p>
  <p>Avec nos salutations les plus chaleureuses,<br/><strong>L'équipe du Rise Hotel</strong></p>
</body>
</html>";

    public const string BookingCancellationSubjectFr = "Annulation confirmée – {BookingNumber}";

    public const string BookingCancellationBodyFr = @"<!DOCTYPE html>
<html lang=""fr"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Annulation confirmée – {BookingNumber}</h2>
  <p>Bonjour {GuestName},</p>
  <p>Votre annulation pour le séjour du {CheckIn} au {CheckOut} est confirmée.</p>

  <h3>Chambres annulées</h3>
  {CancelledRooms}

  <h3>Chambres conservées</h3>
  {RemainingRooms}

  <p>Si vous avez déjà payé, le domaine examinera votre remboursement et vous contactera à ce sujet.</p>
  <p>Bien cordialement,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";

    public const string PaymentLinkSubjectFr = "Votre lien de paiement – {BookingNumber}";

    public const string PaymentLinkBodyFr = @"<!DOCTYPE html>
<html lang=""fr"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Votre lien de paiement – {BookingNumber}</h2>
  <p>Bonjour {GuestName},</p>
  <p>Pour votre séjour du {CheckIn} au {CheckOut}, un montant de <strong>{Amount}</strong> reste à payer.</p>
  <p>Vous pouvez le régler en ligne en toute sécurité grâce au lien ci-dessous.</p>

  {PaymentLink}

  <p>Ce lien est valable {ValidMinutes} minutes ; ensuite, il ne pourra plus être utilisé. {RoomsHeld}</p>
  <p>Bien cordialement,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";

    public const string ReviewRequestSubjectFr = "Comment s’est passé votre séjour ? – {BookingNumber}";

    public const string ReviewRequestBodyFr = @"<!DOCTYPE html>
<html lang=""fr"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Merci pour votre séjour</h2>
  <p>Bonjour {GuestName},</p>
  <p>Merci d’avoir été notre hôte du {CheckIn} au {CheckOut}. Nous espérons que vous gardez un merveilleux souvenir de votre séjour parmi nous.</p>
  <p>Votre avis nous est précieux. Auriez-vous quelques minutes pour le partager ? Vous pouvez le faire directement sur la page de votre réservation {BookingNumber}.</p>

  {ReviewLink}

  <p>Pour ouvrir la page, saisissez l’adresse e-mail utilisée lors de la réservation. Ce lien est personnel, merci de ne pas le partager.</p>
  <p>Bien cordialement,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";
}
