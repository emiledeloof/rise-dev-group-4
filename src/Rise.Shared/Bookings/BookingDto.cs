using Destructurama.Attributed;

namespace Rise.Shared.Bookings;

/// <summary>
/// Visual status of a single cell in the admin booking matrix.
/// </summary>
public enum CellStatus
{
    /// <summary>No booking covers this day — the room is available.</summary>
    Available,

    /// <summary>A paid/confirmed booking occupies this day.</summary>
    Occupied,

    /// <summary>A booking exists but payment has not yet been settled.</summary>
    Temporary,

    /// <summary>the final bill of the booking is closed</summary>
    Settled,

    /// <summary>The room is blocked by an active closure.</summary>
    Closed,
}

public static class BookingDto
{
    public class Index
    {
        public required int Id { get; set; }
        public required string BookingNumber { get; set; }
        public required DateOnly CheckIn { get; set; }
        public required DateOnly CheckOut { get; set; }
        public required string GuestName { get; set; }
        public required decimal TotalAmount { get; set; }
        /// <summary>
        /// Room numbers of the rooms still booked, or of all rooms when the whole booking is cancelled, e.g. ["101", "102"].
        /// </summary>
        public required List<string> RoomNumbers { get; set; }
        /// <summary>
        /// "Cancelled" when all rooms are cancelled, else "Paid" when at least one payment is settled, otherwise "Pending".
        /// </summary>
        public required string Status { get; set; }
        /// <summary>
        /// Nb of rooms in the booking, cancelled ones included.
        /// </summary>
        public required int RoomCount { get; set; }
        /// <summary>
        /// Nb of cancelled rooms.
        /// </summary>
        public required int CancelledRoomCount { get; set; }
        /// <summary>
        /// One of <see cref="BookingRefundStatus"/>, status of the cancelled part.
        /// </summary>
        public required string RefundStatus { get; set; }
    }

    public class Detail
    {
        public required int Id { get; set; }
        public required string BookingNumber { get; set; }

        /// <summary>
        /// For the link to the guest booking page, /booking/details/{AccessToken}.
        /// </summary>
        public required string AccessToken { get; set; }
        public required DateOnly CheckIn { get; set; }
        public required DateOnly CheckOut { get; set; }

        public required GuestDto Guest { get; set; }
        public required List<ConfirmationRoomDto> Rooms { get; set; } = [];

        /// <summary>
        /// True when at least one payment is settled.
        /// </summary>
        public required bool IsPaid { get; set; }

        /// <summary>
        /// True when the guest pays during the stay, the booking is confirmed without a payment.
        /// </summary>
        public bool IsPayOnSite { get; set; }

        /// <summary>
        /// The bill lines, eg the extras booked with the rooms, empty when there are none.
        /// </summary>
        public List<ExtraDto> Extras { get; set; } = [];

        public string? PromotionCode { get; set; }
        public decimal PromotionDiscount { get; set; }
    }

    /// <summary>
    /// A booking as the guest sees it on the booking detail page, without the private data of the admin detail.
    /// </summary>
    public class GuestDetail
    {
        public required string BookingNumber { get; set; }

        /// <summary>
        /// One of <see cref="BookingStatus"/>.
        /// </summary>
        public required string Status { get; set; }
        public required DateOnly CheckIn { get; set; }
        public required DateOnly CheckOut { get; set; }

        /// <summary>
        /// Nb of guests of the stay.
        /// </summary>
        public required int Adults { get; set; }
        public required List<GuestRoomDto> Rooms { get; set; } = [];

        /// <summary>
        /// The extra services booked with the rooms, empty when there are none.
        /// </summary>
        public List<ExtraDto> Extras { get; set; } = [];

        /// <summary>
        /// Sum of the settled payments.
        /// </summary>
        public required decimal PaidAmount { get; set; }

        /// <summary>
        /// Ids of the rooms the guest may cancel today, empty when nothing can be cancelled anymore.
        /// The server decides with Booking.CanGuestCancel in estate time, so the page never guesses the rule.
        /// </summary>
        public List<int> CancellableRoomIds { get; set; } = [];

        /// <summary>
        /// Today in estate time, the day the refunds below are calculated for. The browser may be in another time zone.
        /// </summary>
        public DateOnly Today { get; set; }

        /// <summary>
        /// Paid and not refunded yet, the most the guest can get back for all rooms together.
        /// </summary>
        public decimal RefundableAmount { get; set; }

        /// <summary>
        /// True when the guest may review the stay now: it is over, fully paid and not reviewed yet.
        /// The server decides with Booking.CanBeReviewed in estate time.
        /// </summary>
        public bool CanReview { get; set; }

        /// <summary>
        /// The review the guest already wrote about this stay, null when there is none.
        /// </summary>
        public Reviews.ReviewDto.Guest? Review { get; set; }
    }

    /// <summary>
    /// A step of the refund policy, eg 50 pct back when cancelled on 7 Oct or before.
    /// </summary>
    public class RefundDeadlineDto
    {
        /// <summary>
        /// Last day this refund is given.
        /// </summary>
        public required DateOnly Until { get; set; }
        public required int Percent { get; set; }
    }

    /// <summary>
    /// A line of the bill shown to the guest, eg "Breakfast · 3 nights × 2 guests".
    /// </summary>
    public class ExtraDto
    {
        public required string Description { get; set; }

        /// <summary>
        /// Price of the line, VAT included when VAT applied at booking time.
        /// </summary>
        public required decimal Total { get; set; }

        /// <summary>
        /// True when <see cref="Total"/> includes VAT.
        /// </summary>
        public bool IncludesVat { get; set; }
    }

    /// <summary>
    /// Only the address the confirmation email goes to, the page is reachable without login.
    /// </summary>
    public class GuestDto
    {
        [LogMasked]
        public required string Email { get; set; }
    }

    /// <summary>
    /// A booked room on the confirmation page.
    /// </summary>
    public class ConfirmationRoomDto
    {
        public required string RoomNumber { get; set; }
        public required string RoomName { get; set; }
        /// <summary>
        /// Price of this room for all nights, VAT included when VAT applied at booking time.
        /// </summary>
        public required decimal Total { get; set; }
        /// <summary>
        /// Price of this room for all nights without VAT, for information only, already included in <see cref="Total"/>.
        /// Null when no VAT applied at booking time.
        /// </summary>
        public decimal? TotalExclVat { get; set; }
    }

    /// <summary>
    /// A booked room on the guest booking page.
    /// </summary>
    public class GuestRoomDto
    {
        /// <summary>
        /// Id of the booked room, not of the room itself.
        /// </summary>
        public required int Id { get; set; }
        public required string RoomName { get; set; }

        /// <summary>
        /// Price of this room for all nights, VAT included when VAT applied at booking time.
        /// </summary>
        public required decimal Total { get; set; }

        /// <summary>
        /// True when <see cref="Total"/> includes VAT.
        /// </summary>
        public bool IncludesVat { get; set; }

        /// <summary>
        /// Most guests the room type sleeps, so the guest page knows when the guests no longer fit after a cancellation.
        /// </summary>
        public int MaxGuests { get; set; }

        /// <summary>
        /// Refund of this room by its policy when cancelled on <see cref="GuestDetail.Today"/>,
        /// before the cap of <see cref="GuestDetail.RefundableAmount"/>.
        /// </summary>
        public decimal RefundAmount { get; set; }

        /// <summary>
        /// Biggest refund first, passed ones included, empty when the room is non-refundable.
        /// </summary>
        public List<RefundDeadlineDto> RefundDeadlines { get; set; } = [];
    }

    /// <summary>
    /// Everything about one booking for the admin detail page: the booking, the guest, the stay and the payments.
    /// Holds private guest data, so only return it from admin endpoints.
    /// </summary>
    public class AdminDetail
    {
        public required int Id { get; set; }
        public required string BookingNumber { get; set; }
        public required DateTime CreatedAt { get; set; }
        /// <summary>
        /// Channel through which a manual booking was received (e.g. Phone, E-mail), null for regular website bookings.
        /// </summary>
        public string? Source { get; set; }
        /// <summary>
        /// Payment arrangement chosen when the booking was created, one of <see cref="BookingPaymentOptions"/>.
        /// </summary>
        public string PaymentOption { get; set; } = BookingPaymentOptions.Stripe;
        /// <summary>
        /// "Cancelled" when all rooms are cancelled, else "Paid" when at least one payment is settled, otherwise "Pending".
        /// </summary>
        public required string Status { get; set; }
        /// <summary>
        /// One of <see cref="BookingRefundStatus"/>, status of the cancelled part.
        /// </summary>
        public required string RefundStatus { get; set; }
        public required DateOnly CheckIn { get; set; }
        public required DateOnly CheckOut { get; set; }
        public required int Nights { get; set; }
        /// <summary>
        /// Nb of guests of the stay.
        /// </summary>
        public required int Adults { get; set; }
        /// <summary>
        /// Two letter code of the site language the guest booked in, eg nl.
        /// </summary>
        public required string Language { get; set; }
        /// <summary>
        /// Original total of all rooms for the whole stay, cancelled rooms included.
        /// </summary>
        public required decimal TotalAmount { get; set; }
        /// <summary>
        /// Total of the rooms still booked.
        /// </summary>
        public required decimal ActiveAmount { get; set; }
        /// <summary>
        /// Total of the bill lines, eg the extras booked with the rooms, they are charged on top of the rooms.
        /// </summary>
        public decimal OtherServicesAmount { get; set; }
        /// <summary>
        /// Sum of the settled payments.
        /// </summary>
        public required decimal PaidAmount { get; set; }
        /// <summary>
        /// Sum of the refunds of the cancelled rooms, paid or open, a paid refund counts with the amount paid back.
        /// </summary>
        public required decimal RefundedAmount { get; set; }
        /// <summary>
        /// Sum of the refunds already paid back.
        /// </summary>
        public required decimal RefundPaidAmount { get; set; }
        /// <summary>
        /// Sum of the refunds decided but not paid back yet.
        /// </summary>
        public required decimal RefundOpenAmount { get; set; }
        /// <summary>
        /// What can still be refunded: paid minus already refunded, never below 0.
        /// </summary>
        public required decimal RefundableAmount { get; set; }

        public required AdminGuestDto Guest { get; set; }
        public required List<AdminRoomDto> Rooms { get; set; } = [];
        public required List<AdminPaymentDto> Payments { get; set; } = [];

        /// <summary>
        /// Optional remarks or special requests the guest entered at booking time, null when none.
        /// </summary>
        public string? Remarks { get; set; }
        public string? PromotionCode { get; set; }
        public decimal PromotionDiscount { get; set; }
    }

    /// <summary>
    /// Contact details of the guest, null values are unknown.
    /// </summary>
    public class AdminGuestDto
    {
        public required int Id { get; set; }
        public required string Name { get; set; }
        [LogMasked]
        public required string Email { get; set; }
        [LogMasked]
        public required string Phone { get; set; }
        [LogMasked]
        public required string AddressLine1 { get; set; }
        [LogMasked]
        public string? AddressLine2 { get; set; }
        public required string Country { get; set; }
    }

    /// <summary>
    /// A room assigned to the booking with the rate, price and cancellation policy agreed at booking time.
    /// </summary>
    public class AdminRoomDto
    {
        /// <summary>
        /// Id of the room within this booking, identifies the room when cancelling it.
        /// </summary>
        public required int BookingRoomId { get; set; }
        public required int RoomId { get; set; }
        public required string RoomNumber { get; set; }
        public required string RoomName { get; set; }
        /// <summary>
        /// Most guests the room fits, to check if the guests still fit after a cancellation.
        /// </summary>
        public required int MaxGuests { get; set; }
        /// <summary>
        /// Name of the rate at booking time, a later rename doesn't change it.
        /// </summary>
        public required string RateName { get; set; }
        public required decimal PricePerNight { get; set; }
        /// <summary>
        /// Price of this room for all nights.
        /// </summary>
        public required decimal Total { get; set; }
        public decimal DiscountAmount { get; set; }

        /// <summary>
        /// Cancellation policy copied at booking time, later changes to the rate don't apply.
        /// </summary>
        public required bool IsRefundable { get; set; }
        public required int FullRefundDays { get; set; }
        public required int PartialRefundDays { get; set; }
        public required int PartialRefundPercent { get; set; }
        /// <summary>
        /// Last day with a full refund, null for a non-refundable rate.
        /// </summary>
        public DateOnly? FullRefundUntil { get; set; }
        /// <summary>
        /// Last day with a partial refund, null for a non-refundable rate.
        /// </summary>
        public DateOnly? PartialRefundUntil { get; set; }
        /// <summary>
        /// Date the refund of this room is calculated for: its cancellation date when cancelled, otherwise today.
        /// </summary>
        public required DateOnly RefundReferenceDate { get; set; }
        /// <summary>
        /// Pct the policy gives back on <see cref="RefundReferenceDate"/>, eg 100, 50 or 0.
        /// </summary>
        public required int RefundPercent { get; set; }
        /// <summary>
        /// Refund the policy gives for this room on <see cref="RefundReferenceDate"/>, prefills the cancel form and the refund decision.
        /// </summary>
        public required decimal RefundAmount { get; set; }
        /// <summary>
        /// Null while the room is not cancelled.
        /// </summary>
        public AdminRoomCancellationDto? Cancellation { get; set; }
    }

    /// <summary>
    /// When and why the room was cancelled, the refund that was decided and whether it was paid back.
    /// </summary>
    public class AdminRoomCancellationDto
    {
        public required DateTime CancelledAt { get; set; }
        public required string Reason { get; set; }
        /// <summary>
        /// Refund the admin decided on, 0 means no refund, null means it still has to be decided.
        /// </summary>
        public required decimal? RefundAmount { get; set; }
        /// <summary>
        /// Day the refund was paid back, null while it is open.
        /// </summary>
        public DateOnly? RefundPaidOn { get; set; }
        /// <summary>
        /// What was actually paid back, null while it is open.
        /// </summary>
        public decimal? RefundPaidAmount { get; set; }
        public string? RefundNote { get; set; }
    }

    public class AdminPaymentDto
    {
        public required int Id { get; set; }
        public required decimal Amount { get; set; }
        public DateTime? PaidAt { get; set; }
        public string? InvoiceNumber { get; set; }
        public string? CardBrand { get; set; }
        public string? CardLast4 { get; set; }
        public string? StripeReceiptUrl { get; set; }
        /// <summary>
        /// One of <see cref="Billing.PaymentMethods"/>.
        /// </summary>
        public string Method { get; set; } = Billing.PaymentMethods.Online;
        public string? Reference { get; set; }
    }

    /// <summary>
    /// The few facts the booking popup of the matrix shows, without the refund rules, payments and address of the admin detail.
    /// </summary>
    public class Summary
    {
        public required string BookingNumber { get; set; }

        /// <summary>
        /// One of <see cref="BookingStatus"/>.
        /// </summary>
        public required string Status { get; set; }
        public required DateOnly CheckIn { get; set; }
        public required DateOnly CheckOut { get; set; }
        public required int Nights { get; set; }
        public required string GuestName { get; set; }
        [LogMasked]
        public required string GuestEmail { get; set; }
        [LogMasked]
        public required string GuestPhone { get; set; }

        /// <summary>
        /// Room numbers of the booking, cancelled ones included, e.g. ["101", "103"].
        /// </summary>
        public required List<string> RoomNumbers { get; set; }
    }

    public class MatrixClosure
    {
        public required int Id { get; set; }
        public required DateOnly From { get; set; }
        public required DateOnly To { get; set; }
        public string? Reason { get; set; }
    }

    /// <summary>
    /// One room row in the admin booking matrix, with all bookings that overlap the requested window.
    /// </summary>
    public class MatrixRow
    {
        public required int RoomId { get; set; }
        public required string RoomNumber { get; set; }
        public required string RoomName { get; set; }
        public required List<MatrixBooking> Bookings { get; set; }
        public required List<MatrixClosure> Closures { get; set; }
    }

    /// <summary>
    /// A single booking entry rendered as a coloured span inside the matrix grid.
    /// </summary>
    public class MatrixBooking
    {
        public required int Id { get; set; }
        public required string BookingNumber { get; set; }
        public required string GuestName { get; set; }
        public required DateOnly CheckIn { get; set; }
        public required DateOnly CheckOut { get; set; }
        /// <summary>
        /// people in the booking, shown in the excel export
        /// </summary>
        public int Adults { get; set; }
        /// <summary>
        /// Visual cell status derived from the payment state of this booking.
        /// <see cref="CellStatus.Occupied"/> when at least one payment is settled,
        /// <see cref="CellStatus.Temporary"/> when the booking exists but is unpaid.
        /// </summary>
        public required CellStatus Status { get; set; }
    }
}
