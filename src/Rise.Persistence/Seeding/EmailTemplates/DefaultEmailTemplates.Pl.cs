namespace Rise.Persistence.Seeding.EmailTemplates;

public static partial class DefaultEmailTemplates
{
    // Polish versions, same HTML and placeholders as the English ones

    public const string BookingConfirmationSubjectPl = "Potwierdzenie rezerwacji – {BookingNumber}";

    public const string BookingConfirmationBodyPl = @"<!DOCTYPE html>
<html lang=""pl"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2 style=""color: #2c5f8a;"">Rezerwacja potwierdzona – {BookingNumber}</h2>
  <p>Dzień dobry {GuestName},</p>
  <p>Dziękujemy za płatność. Państwa rezerwacja została potwierdzona. Poniżej znajdują się szczegóły rezerwacji:</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Zameldowanie</th><td style=""padding: 6px 0;"">{CheckIn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Wymeldowanie</th><td style=""padding: 6px 0;"">{CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Noce</th><td style=""padding: 6px 0;"">{Nights}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Dorośli</th><td style=""padding: 6px 0;"">{Adults}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Kwota całkowita</th><td style=""padding: 6px 0;"">{TotalAmount}</td></tr>
  </table>

  <h3>Szczegóły pokoi</h3>
  {RoomsTable}

  {BookingLink}

  <p style=""margin-top: 1.5rem;"">Z niecierpliwością czekamy na Państwa przyjazd!</p>
  <p>Z poważaniem,<br/><strong>Zespół Rise Hotel</strong></p>
</body>
</html>";

    public const string BookingConfirmationPayOnSiteSubjectPl = "Potwierdzenie rezerwacji – {BookingNumber}";

    public const string BookingConfirmationPayOnSiteBodyPl = @"<!DOCTYPE html>
<html lang=""pl"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2 style=""color: #2c5f8a;"">Rezerwacja potwierdzona – {BookingNumber}</h2>
  <p>Dzień dobry {GuestName},</p>
  <p>Dziękujemy za rezerwację. Państwa rezerwacja została potwierdzona, całkowitą kwotę płacą Państwo w trakcie pobytu. Poniżej znajdują się szczegóły rezerwacji:</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Zameldowanie</th><td style=""padding: 6px 0;"">{CheckIn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Wymeldowanie</th><td style=""padding: 6px 0;"">{CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Noce</th><td style=""padding: 6px 0;"">{Nights}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Dorośli</th><td style=""padding: 6px 0;"">{Adults}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Kwota do zapłaty na miejscu</th><td style=""padding: 6px 0;"">{TotalAmount}</td></tr>
  </table>

  <h3>Szczegóły pokoi</h3>
  {RoomsTable}

  {BookingLink}

  <p style=""margin-top: 1.5rem;"">Z niecierpliwością czekamy na Państwa przyjazd!</p>
  <p>Z poważaniem,<br/><strong>Zespół Rise Hotel</strong></p>
</body>
</html>";

    public const string RefundDecisionSubjectPl = "Anulowanie rezerwacji – {BookingNumber}";

    public const string RefundDecisionBodyPl = @"<!DOCTYPE html>
<html lang=""pl"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: Georgia, 'Times New Roman', serif; color: #333; line-height: 1.6;"">
  <h2 style=""color: #2c5f8a; font-weight: normal; letter-spacing: 0.5px;"">Anulowanie rezerwacji – {BookingNumber}</h2>
  <p>Dzień dobry {GuestName},</p>
  <p>{CancellationScope} Żałujemy, że nie będziemy mieli przyjemności gościć Państwa w tych dniach, i chcielibyśmy poinformować o wyniku anulowania.</p>

  <table style=""border-collapse: collapse; margin-bottom: 1rem;"">
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Pobyt</th><td style=""padding: 6px 0;"">{CheckIn} – {CheckOut}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Data anulowania</th><td style=""padding: 6px 0;"">{CancelledOn}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Powód</th><td style=""padding: 6px 0;"">{CancellationReason}</td></tr>
    <tr><th style=""padding: 6px 16px 6px 0; text-align: left;"">Łączny zwrot</th><td style=""padding: 6px 0;""><strong>{TotalRefund}</strong></td></tr>
  </table>

  <h3 style=""font-weight: normal;"">Anulowane pokoje</h3>
  {RoomsTable}

  <p style=""margin-top: 1.5rem;"">{RefundMessage}</p>
  <p>W razie pytań wystarczy odpowiedzieć na tę wiadomość, nasz zespół chętnie pomoże. Mamy nadzieję gościć Państwa w Rise innym razem.</p>
  <p>Z najserdeczniejszymi pozdrowieniami,<br/><strong>Zespół Rise Hotel</strong></p>
</body>
</html>";

    public const string BookingCancellationSubjectPl = "Anulowanie potwierdzone – {BookingNumber}";

    public const string BookingCancellationBodyPl = @"<!DOCTYPE html>
<html lang=""pl"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Anulowanie potwierdzone – {BookingNumber}</h2>
  <p>Dzień dobry {GuestName},</p>
  <p>Anulowanie pobytu od {CheckIn} do {CheckOut} zostało potwierdzone.</p>

  <h3>Anulowane pokoje</h3>
  {CancelledRooms}

  <h3>Pokoje, które Państwo zachowują</h3>
  {RemainingRooms}

  <p>Jeśli dokonali już Państwo płatności, obiekt rozpatrzy zwrot i skontaktuje się z Państwem w tej sprawie.</p>
  <p>Z poważaniem,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";

    public const string PaymentLinkSubjectPl = "Twój link do płatności – {BookingNumber}";

    public const string PaymentLinkBodyPl = @"<!DOCTYPE html>
<html lang=""pl"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Twój link do płatności – {BookingNumber}</h2>
  <p>Szanowni Państwo {GuestName},</p>
  <p>Za pobyt od {CheckIn} do {CheckOut} pozostaje do zapłaty kwota <strong>{Amount}</strong>.</p>
  <p>Mogą Państwo bezpiecznie zapłacić online, korzystając z poniższego linku.</p>

  {PaymentLink}

  <p>Link jest ważny przez {ValidMinutes} minut, potem nie będzie już działał. {RoomsHeld}</p>
  <p>Z poważaniem,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";

    public const string ReviewRequestSubjectPl = "Jak minął Państwa pobyt? – {BookingNumber}";

    public const string ReviewRequestBodyPl = @"<!DOCTYPE html>
<html lang=""pl"">
<head><meta charset=""UTF-8""></head>
<body style=""font-family: sans-serif; color: #333;"">
  <h2>Dziękujemy za pobyt</h2>
  <p>Dzień dobry {GuestName},</p>
  <p>Dziękujemy, że byli Państwo naszymi gośćmi od {CheckIn} do {CheckOut}. Mamy nadzieję, że z przyjemnością wspominają Państwo dni spędzone u nas.</p>
  <p>Państwa opinia jest dla nas bardzo cenna. Czy zechcą Państwo poświęcić kilka minut na napisanie recenzji? Można to zrobić bezpośrednio na stronie rezerwacji {BookingNumber}.</p>

  {ReviewLink}

  <p>Aby otworzyć stronę, prosimy podać adres e-mail użyty przy rezerwacji. Ten link jest osobisty, prosimy go nie udostępniać.</p>
  <p>Z poważaniem,<br/><strong>La Vigna di Maria</strong></p>
</body>
</html>";
}
