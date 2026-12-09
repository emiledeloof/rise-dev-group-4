namespace Rise.Domain.Bookings;

/// <summary>
/// A payment for a <see cref="Booking"/>, a Stripe one is created via <see cref="Booking.AddPayment"/>,
/// one taken on site via <see cref="Booking.RecordPayment"/>.
/// </summary>
public class Payment : Entity
{
    public const int ReferenceMaxLength = 100;

    /// <summary>
    /// How long a payment link sent by e-mail stays valid, the rooms of an unpaid booking are held that long.
    /// </summary>
    public static readonly TimeSpan LinkValidity = TimeSpan.FromMinutes(15);

    public Booking Booking { get; private set; } = default!;
    public decimal Amount { get; private set; }
    public PaymentMethod Method { get; private set; } = PaymentMethod.Online;
    /// <summary>
    /// Optional note of an on-site payment, eg the receipt or terminal slip number.
    /// </summary>
    public string? Reference { get; private set; }
    public string? StripeCheckoutSession { get; private set; }
    public string? StripeCheckoutUrl { get; private set; }
    /// <summary>
    /// Used to download the Stripe invoice.
    /// </summary>
    public string? StripeInvoice { get; private set; }
    public string? InvoiceNumber { get; private set; }
    public DateTime? PaidAt { get; private set; }
    /// <summary>
    /// The Stripe PaymentIntent (pi_...), links the payment to the Stripe dashboard.
    /// </summary>
    public string? StripePaymentIntent { get; private set; }
    /// <summary>
    /// Stripe's hosted payment receipt, the payment confirmation shown to the customer.
    /// </summary>
    public string? StripeReceiptUrl { get; private set; }
    public string? CardBrand { get; private set; }
    public string? CardLast4 { get; private set; }

    /// <summary>
    /// Set when the admin e-mails the link to the guest, after this moment the link expires
    /// and an unpaid booking gives its rooms back, see <see cref="Booking.ExpirePaymentLink"/>.
    /// Null while the link was never sent.
    /// </summary>
    public DateTime? LinkExpiresAt { get; private set; }

    public bool IsPaid => PaidAt is not null;

    /// <summary>
    /// An online payment with a Stripe link the guest can still open.
    /// </summary>
    public bool HasOpenLink => !IsPaid && !IsOnSite && !string.IsNullOrWhiteSpace(StripeCheckoutUrl);

    /// <summary>
    /// Recorded by the admin, not through Stripe.
    /// </summary>
    public bool IsOnSite => Method != PaymentMethod.Online;

    /// <summary>
    /// Entity Framework Core Constructor
    /// </summary>
    private Payment()
    {
    }

    internal Payment(Booking booking, decimal amount, string? stripeCheckoutSession, string? stripeCheckoutUrl = null)
    {
        Booking = Guard.Against.Null(booking);
        Amount = Guard.Against.NegativeOrZero(amount);
        StripeCheckoutSession = stripeCheckoutSession;
        StripeCheckoutUrl = string.IsNullOrWhiteSpace(stripeCheckoutUrl) ? null : stripeCheckoutUrl.Trim();
    }

    /// <summary>
    /// A payment taken on site, it is paid the moment it is recorded.
    /// </summary>
    internal Payment(Booking booking, decimal amount, PaymentMethod method, DateTime paidAt, string? reference)
        : this(booking, amount, stripeCheckoutSession: null)
    {
        Guard.Against.EnumOutOfRange(method);

        if (method == PaymentMethod.Online)
            throw new ArgumentException("An online payment goes through Stripe.", nameof(method));

        var trimmed = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        if (trimmed?.Length > ReferenceMaxLength)
            throw new ArgumentException($"The reference can't be longer than {ReferenceMaxLength} characters.", nameof(reference));

        Method = method;
        Reference = trimmed;
        PaidAt = paidAt;
    }

    /// <summary>
    /// Follows the price of the booking while unpaid, eg when a room was cancelled before the guest started the checkout.
    /// </summary>
    public void ChangeAmount(decimal amount)
    {
        if (IsPaid)
            throw new InvalidOperationException("The amount of a paid payment can't change.");

        Amount = Guard.Against.NegativeOrZero(amount);
    }

    public void SetStripeCheckoutSession(string stripeCheckoutSession, string? stripeCheckoutUrl = null)
    {
        if (string.IsNullOrWhiteSpace(stripeCheckoutSession))
            throw new ArgumentException("A Stripe Checkout Session is required.", nameof(stripeCheckoutSession));

        if (!string.IsNullOrWhiteSpace(StripeCheckoutSession) &&
            StripeCheckoutSession != stripeCheckoutSession)
            throw new InvalidOperationException("The payment already has a different Stripe Checkout Session.");

        StripeCheckoutSession = stripeCheckoutSession;
        if (!string.IsNullOrWhiteSpace(stripeCheckoutUrl))
            StripeCheckoutUrl = stripeCheckoutUrl.Trim();
    }

    /// <summary>
    /// The link was e-mailed to the guest, it stays valid for <see cref="LinkValidity"/>.
    /// Sending it again starts the time again.
    /// </summary>
    public void MarkLinkSent(DateTime sentAt)
    {
        if (!HasOpenLink)
            throw new InvalidOperationException("Only an unpaid Stripe payment with a link can be sent.");

        LinkExpiresAt = sentAt + LinkValidity;
    }

    /// <summary>
    /// The guest completed the Stripe page just before the link ran out, but the payment isn't recorded yet
    /// (the webhook is late, lost, or the payment method confirms later). The link no longer runs out,
    /// so it isn't retried every minute; the webhook marks it as paid, otherwise the admin sees it open on the bill.
    /// </summary>
    public void StopLinkExpiry() => LinkExpiresAt = null;

    public void MarkAsPaid(DateTime paidAt, string? stripeInvoice = null, string? invoiceNumber = null)
    {
        if (IsPaid)
            throw new InvalidOperationException("The payment is already paid.");

        PaidAt = paidAt;
        StripeInvoice = stripeInvoice;
        InvoiceNumber = invoiceNumber;
    }

    /// <summary>
    /// Stores the payment details Stripe returned for the paid Checkout Session.
    /// </summary>
    public void SetStripePaymentDetails(string paymentIntent, string? receiptUrl, string? cardBrand, string? cardLast4)
    {
        StripePaymentIntent = Guard.Against.NullOrWhiteSpace(paymentIntent);
        StripeReceiptUrl = receiptUrl;
        CardBrand = cardBrand;
        CardLast4 = cardLast4;
    }
}
