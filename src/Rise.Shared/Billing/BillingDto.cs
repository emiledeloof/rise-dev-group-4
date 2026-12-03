namespace Rise.Shared.Billing;

public static class BillingDto
{
    /// <summary>
    /// The final bill of a booking. All amounts include VAT unless named net.
    /// </summary>
    public class Bill
    {
        public required int BookingId { get; set; }
        public required string BookingNumber { get; set; }
        /// <summary>
        /// One of <see cref="Bookings.BookingStatus"/>.
        /// </summary>
        public required string Status { get; set; }
        public required string GuestName { get; set; }
        public required DateOnly CheckIn { get; set; }
        public required DateOnly CheckOut { get; set; }
        public required int Nights { get; set; }
        /// <summary>
        /// Nb of guests of the stay, a per person extra service is charged for each of them.
        /// </summary>
        public int Adults { get; set; }

        public required List<AccommodationLine> Accommodation { get; set; } = [];
        /// <summary>
        /// Free lines the admin typed in for what the guest used, eg minibar.
        /// Not the extra services of the catalogue, those are in <see cref="ExtraServices"/>.
        /// </summary>
        public required List<OtherServiceLine> OtherServices { get; set; } = [];
        /// <summary>
        /// Extra services of the catalogue on this booking, eg breakfast, with the name and price copied when they were added.
        /// </summary>
        public List<OtherServiceLine> ExtraServices { get; set; } = [];

        /// <summary>
        /// The rooms still booked, a cancelled room only counts through its fee in <see cref="CancellationFeesTotal"/>.
        /// </summary>
        public required decimal AccommodationTotal { get; set; }
        /// <summary>
        /// What the hotel keeps of the cancelled rooms, see <see cref="AccommodationLine.CancellationFee"/>.
        /// </summary>
        public required decimal CancellationFeesTotal { get; set; }
        public required decimal OtherServicesTotal { get; set; }
        public decimal ExtraServicesTotal { get; set; }
        /// <summary>
        /// The VAT included in <see cref="Total"/>, one group per VAT pct.
        /// </summary>
        public required List<VatGroup> VatGroups { get; set; } = [];
        public required decimal NetAmount { get; set; }
        public required decimal VatAmount { get; set; }
        public required decimal Total { get; set; }

        public string? PromotionCode { get; set; }
        public decimal PromotionDiscount { get; set; }

        public required List<Payment> Payments { get; set; } = [];
        /// <summary>
        /// Sum of the settled payments, online and on site, open Stripe sessions don't count.
        /// </summary>
        public required decimal PaidAmount { get; set; }
        /// <summary>
        /// Sum of the refunds recorded on the cancelled rooms, the admin pays them back by hand.
        /// </summary>
        public required decimal RefundedAmount { get; set; }
        /// <summary>
        /// What the guest still has to pay after the payments and refunds, negative when the guest paid too much,
        /// 0 for a fully cancelled booking.
        /// </summary>
        public required decimal OutstandingBalance { get; set; }

        /// <summary>
        /// All rooms are cancelled, the bill can't be changed anymore.
        /// </summary>
        public bool IsCancelled => Status == Bookings.BookingStatus.Cancelled;

        /// <summary>null while the bill is not settled</summary>
        public DateTime? SettledAt { get; set; }

        public bool IsSettled => SettledAt is not null;

        /// <summary>
        /// VAT is switched on in the general settings, the bill is then printed with its VAT details by default.
        /// </summary>
        public bool IsVatEnabled { get; set; }

        /// <summary>a cancelled or settled bill can not be changed anymore</summary>
        public bool IsClosed => IsCancelled || IsSettled;

        /// <summary>
        /// An e-mailed payment link that runs out unpaid frees the rooms: an online booking with nothing paid
        /// whose stay hasn't started. False for pay on site or not yet paid bookings, they keep their rooms.
        /// </summary>
        public bool LinkHoldsRooms { get; set; }

        /// <summary>
        /// Some rooms are cancelled, the bill of the remaining rooms stays open.
        /// </summary>
        public bool IsPartiallyCancelled => !IsCancelled && Accommodation.Any(x => x.IsCancelled);
    }

    /// <summary>
    /// A booked room with the price agreed at booking time, a cancelled room stays on the bill for the records.
    /// </summary>
    public class AccommodationLine
    {
        public required string RoomNumber { get; set; }
        public required string RoomName { get; set; }
        public required string RateName { get; set; }
        public required int Nights { get; set; }
        public required decimal PricePerNight { get; set; }
        public required decimal VatPercentage { get; set; }
        /// <summary>
        /// The price of the whole stay as agreed, also for a cancelled room.
        /// </summary>
        public required decimal Total { get; set; }
        /// <summary>
        /// The part of a cancelled room's price the hotel keeps, 0 for a room still booked.
        /// </summary>
        public decimal CancellationFee { get; set; }
        /// <summary>
        /// Null while the room is not cancelled.
        /// </summary>
        public Cancellation? Cancellation { get; set; }

        public bool IsCancelled => Cancellation is not null;

        /// <summary>
        /// What this room adds to the total of the bill.
        /// </summary>
        public decimal ChargedAmount => IsCancelled ? CancellationFee : Total;
    }

    /// <summary>
    /// A line on the bill, a free one in <see cref="Bill.OtherServices"/> or an extra service in <see cref="Bill.ExtraServices"/>.
    /// </summary>
    public class OtherServiceLine
    {
        public required int Id { get; set; }
        public required string Description { get; set; }
        public required int Quantity { get; set; }
        public required decimal UnitPrice { get; set; }
        public required decimal VatPercentage { get; set; }
        public required decimal Total { get; set; }
    }

    /// <summary>
    /// All lines with the same VAT pct, eg the rooms at 10 % or the minibar at 22 %.
    /// </summary>
    public class VatGroup
    {
        public required decimal VatPercentage { get; set; }
        public required decimal GrossAmount { get; set; }
        public required decimal NetAmount { get; set; }
        public required decimal VatAmount { get; set; }
    }

    public class Payment
    {
        public required int Id { get; set; }
        public required decimal Amount { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? PaidAt { get; set; }
        public string? InvoiceNumber { get; set; }
        public string? CardBrand { get; set; }
        public string? CardLast4 { get; set; }
        public string? StripeReceiptUrl { get; set; }
        /// <summary>
        /// One of <see cref="PaymentMethods"/>.
        /// </summary>
        public string Method { get; set; } = PaymentMethods.Online;
        public string? Reference { get; set; }
        public string? CheckoutUrl { get; set; }

        /// <summary>
        /// When the e-mailed link runs out, null while it was never sent.
        /// </summary>
        public DateTime? LinkExpiresAt { get; set; }

        public bool IsPaid => PaidAt is not null;

        /// <summary>
        /// Recorded by the admin, only these can be deleted.
        /// </summary>
        public bool IsOnSite => PaymentMethods.IsOnSite(Method);
    }

    /// <summary>
    /// The cancellation of one room, see <see cref="AccommodationLine.Cancellation"/>.
    /// </summary>
    public class Cancellation
    {
        public required DateTime CancelledAt { get; set; }
        public required string Reason { get; set; }
        public required decimal RefundAmount { get; set; }

        /// <summary>
        /// The admin still has to decide the refund, until then <see cref="RefundAmount"/> is 0.
        /// </summary>
        public bool NeedsRefundDecision { get; set; }
    }

    /// <summary>
    /// Result of creating an additional Stripe payment link for a booking.
    /// </summary>
    public class PaymentLinkResult
    {
        /// <summary>
        /// The new payment, to send its link by e-mail.
        /// </summary>
        public int PaymentId { get; set; }
        public required string PaymentLinkUrl { get; set; }
        public required Bill Bill { get; set; }
    }
}
