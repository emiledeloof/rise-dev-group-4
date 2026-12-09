using System.Linq.Expressions;
using Rise.Domain.Guests;
using Rise.Domain.Promotions;
using Rise.Domain.Rooms;

namespace Rise.Domain.Bookings;

/// <summary>
/// A booking of one or more rooms by a <see cref="Guest"/> for a period of time.
/// </summary>
public class Booking : Entity
{
    /// <summary>
    /// Max length of <see cref="Source"/>.
    /// </summary>
    public const int SourceMaxLength = 100;

    /// <summary>
    /// Readable booking number with booking date and hotel initials, e.g. 20261007-SVM-000042.
    /// </summary>
    public string BookingNumber { get; private set; } = default!;

    /// <summary>
    /// Secret in the link the guest gets, /booking/details/{AccessToken}, whoever has the link sees the booking.
    /// A random UUID as 32 hex chars without dashes, unlike the booking number it can't be guessed.
    /// </summary>
    public string AccessToken { get; private set; } = Guid.NewGuid().ToString("N");

    public Guest Guest { get; private set; } = default!;
    public DateOnly CheckIn { get; private set; }
    public DateOnly CheckOut { get; private set; }

    /// <summary>
    /// Max length of <see cref="Remarks"/>.
    /// </summary>
    public const int RemarksMaxLength = 500;

    /// <summary>
    /// Optional free-text remarks or special requests the guest added at booking time.
    /// </summary>
    public string? Remarks { get; private set; }

    /// <summary>
    /// Channel through which a manual booking was received (e.g. Phone, E-mail), null for regular website bookings.
    /// </summary>
    public string? Source { get; private set; }

    /// <summary>
    /// Payment arrangement agreed when creating the booking, defaults to <see cref="BookingPaymentOption.Stripe"/>.
    /// </summary>
    public BookingPaymentOption PaymentOption { get; private set; } = BookingPaymentOption.Stripe;

    /// <summary>
    /// Nb of guests of the stay, chosen in the search, at least 1.
    /// </summary>
    public int Adults { get; private set; }

    /// <summary>
    /// Two letter code of the site language the guest booked in, eg nl, for the admin and the emails to the guest.
    /// </summary>
    public string Language { get; private set; } = Common.Language.Default;

    private readonly List<BookingRoom> _rooms = [];
    public IReadOnlyList<BookingRoom> Rooms => _rooms.AsReadOnly();

    private readonly List<Payment> _payments = [];
    public IReadOnlyList<Payment> Payments => _payments.AsReadOnly();

    /// <summary>
    /// Free lines the admin adds to the bill for what the guest used, eg minibar or an excursion.
    /// </summary>
    private readonly List<BillLine> _billLines = [];
    public IReadOnlyList<BillLine> BillLines => _billLines.AsReadOnly();

    /// <summary>
    /// Nb of nights of the stay.
    /// </summary>
    public int Nights => CheckOut.DayNumber - CheckIn.DayNumber;

    /// <summary>
    /// Rooms that are still part of the stay, the rooms must be loaded.
    /// </summary>
    public IReadOnlyList<BookingRoom> ActiveRooms => _rooms.Where(x => !x.IsDeleted && !x.IsCancelled).ToList();

    /// <summary>
    /// True when all rooms are cancelled, derived from the rooms so it can't get out of sync, the rooms must be loaded.
    /// A cancelled booking keeps its rooms, prices and payments for the admin.
    /// </summary>
    public bool IsCancelled => _rooms.Any(x => !x.IsDeleted) && _rooms.Where(x => !x.IsDeleted).All(x => x.IsCancelled);

    /// <summary>
    /// True when some but not all rooms are cancelled, the rooms must be loaded.
    /// </summary>
    public bool IsPartiallyCancelled => !IsCancelled && _rooms.Any(x => !x.IsDeleted && x.IsCancelled);

    /// <summary>
    /// Price of the rooms that are still part of the stay, what a new checkout charges, the rooms must be loaded.
    /// </summary>
    public decimal ActiveAmount => ActiveRooms.Sum(x => x.TotalPrice);

    /// <summary>
    /// What a new checkout charges: the active rooms (minus their discounts) and the bill lines.
    /// The rooms and the bill lines must be loaded.
    /// </summary>
    public decimal AmountDue => Math.Max(0m, ActiveRooms.Sum(x => x.DiscountedTotal) + _billLines.Where(x => !x.IsDeleted).Sum(x => x.Total));

    /// <summary>
    /// Optional promotion code applied to this booking.
    /// </summary>
    public int? PromotionCodeId { get; private set; }
    public PromotionCode? PromotionCode { get; private set; }
    public string? AppliedPromotionCode { get; private set; }

    /// <summary>
    /// Sum of promotion discounts across all rooms in this booking.
    /// </summary>
    public decimal PromotionDiscount => _rooms.Where(x => !x.IsDeleted).Sum(x => x.DiscountAmount);

    /// <summary>
    /// Sum of promotion discounts for rooms that are still active (not cancelled).
    /// </summary>
    public decimal ActivePromotionDiscount => ActiveRooms.Sum(x => x.DiscountAmount);

    /// <summary>
    /// Sum of the refunds of the cancelled rooms, paid or still open, the rooms must be loaded.
    /// A paid refund counts with the amount actually paid back.
    /// </summary>
    public decimal RefundedAmount => _rooms.Where(x => !x.IsDeleted).Sum(x => x.EffectiveRefund);

    /// <summary>
    /// Sum of the refunds already paid back, the rooms must be loaded.
    /// </summary>
    public decimal RefundPaidTotal => _rooms.Where(x => !x.IsDeleted && x.IsRefundPaid).Sum(x => x.RefundPaidAmount ?? 0m);

    /// <summary>
    /// Sum of the refunds decided but not paid back yet, what the admin still has to pay, the rooms must be loaded.
    /// </summary>
    public decimal RefundOpenAmount => _rooms.Where(x => !x.IsDeleted && x.HasOpenRefund).Sum(x => x.RefundAmount ?? 0m);

    /// <summary>set by settle, a settled bill is closed and can not be changed anymore</summary>
    public DateTime? SettledAt { get; private set; }

    public bool IsSettled => SettledAt is not null;

    // who booked, as typed on the form of this booking (see RecordBooker), and the customer on its bill:
    // an invoice must show the full name and address of the customer of that sale (VAT directive 2006/112/EC art. 226(5))
    // ! the guest found by the email is never changed by the anonymous form, so what was typed lives here, not on the guest
    // a bill must be kept 10 years even after the guest asked to be erased, so the erasure keeps the name and address
    // null on a booking made before these fields were filled at booking time, it then falls back to the guest

    /// <summary>name typed for this booking, the customer on its bill</summary>
    public string? BilledName { get; private set; }

    /// <summary>street typed for this booking, on its bill</summary>
    public string? BilledAddressLine1 { get; private set; }

    public string? BilledAddressLine2 { get; private set; }

    public string? BilledCountry { get; private set; }

    /// <summary>
    /// phone typed for this booking, to reach the person who booked it. Not on the bill, so the erasure always clears it.
    /// </summary>
    public string? ContactPhone { get; private set; }

    // what the admin screens and e-mails show for who booked: what was typed for this booking, else the guest
    // (a booking made before it was kept on the booking). ! once the guest is erased they show the erased guest:
    // the copy kept for the bill may only be used for the bill (GDPR art. 17(3)(b), kept for that purpose only)
    //
    // * the rule for the name and the phone is written once, as an expression: a query runs it in SQL (sort, list,
    //   matrix, through QueryRule.Inline in the services) and ContactName/ContactPhoneOrGuest run the compiled copy,
    //   so the screens, the sort and the e-mails can never disagree on who booked

    /// <summary>name of the person who booked, as an expression so a query can sort and project on it in SQL</summary>
    public static readonly Expression<Func<Booking, string>> ContactNameExpression =
        b => b.Guest.AnonymizedAt == null && b.BilledName != null ? b.BilledName : b.Guest.Name;

    /// <summary>phone of the person who booked, as an expression so a query can project it in SQL</summary>
    public static readonly Expression<Func<Booking, string>> ContactPhoneExpression =
        b => b.Guest.AnonymizedAt == null && b.ContactPhone != null ? b.ContactPhone : b.Guest.Phone;

    // ! declared after the expressions, static fields are set in the order they are written
    private static readonly Func<Booking, string> ContactNameOf = ContactNameExpression.Compile();
    private static readonly Func<Booking, string> ContactPhoneOf = ContactPhoneExpression.Compile();

    /// <summary>name of the person who booked, for the admin screens and e-mails</summary>
    public string ContactName => ContactNameOf(this);

    /// <summary>phone of the person who booked, for the admin screens</summary>
    public string ContactPhoneOrGuest => ContactPhoneOf(this);

    /// <summary>address of the person who booked, for the admin screens</summary>
    public GuestAddress ContactAddress => Guest.IsAnonymized || BilledAddressLine1 is null || BilledCountry is null
        ? Guest.Address
        : new GuestAddress(BilledAddressLine1, BilledAddressLine2, BilledCountry);

    /// <summary>
    /// Sum of the settled payments, the most that can be refunded.
    /// </summary>
    public decimal PaidAmount => _payments.Where(x => x.IsPaid && !x.IsDeleted).Sum(x => x.Amount);

    /// <summary>
    /// The part of <see cref="PaidAmount"/> the admin recorded on site, eg cash for the minibar.
    /// </summary>
    public decimal OnSitePaidAmount => _payments.Where(x => x.IsPaid && !x.IsDeleted && x.IsOnSite).Sum(x => x.Amount);

    /// <summary>
    /// True when what was paid, minus the refunds, covers the rooms still booked and the bill lines,
    /// the same balance as the final bill, the rooms, the payments and the bill lines must be loaded.
    /// A cancelled booking is never fully paid, there is no stay to pay for.
    /// </summary>
    public bool IsFullyPaid => !IsCancelled && PaidAmount - RefundedAmount >= AmountDue;

    /// <summary>
    /// The guest can review the stay from the check-out day on (estate time), once it is fully paid and not cancelled.
    /// One review per booking is checked by the caller, the review is not part of the booking.
    /// The rooms, the payments and the bill lines must be loaded.
    /// </summary>
    public bool CanBeReviewed(DateOnly today) => !IsDeleted && today >= CheckOut && IsFullyPaid;

    /// <summary>
    /// Nb of days after the check-out, or after the settlement when the bill was settled later,
    /// the review e-mail can still go out, so a day the job didn't run is caught up.
    /// </summary>
    public const int ReviewRequestDays = 7;

    /// <summary>
    /// When the e-mail asking the guest for a review was sent, null while it wasn't. It goes out once per booking.
    /// </summary>
    public DateTime? ReviewRequestSentAt { get; private set; }

    /// <summary>
    /// True when the guest should get the review e-mail today: only once the bill is settled, from the day after
    /// the check-out (estate time) up to <see cref="ReviewRequestDays"/> days after the check-out or the settlement,
    /// whichever is later, so a bill settled late still sends it, while a stay settled long ago never does.
    /// Never twice, never to an erased guest and only for a stay that can be reviewed.
    /// Whether the stay already has a review is checked by the caller.
    /// The guest, the rooms, the payments and the bill lines must be loaded.
    /// </summary>
    public bool IsDueForReviewRequest(DateOnly today)
        => ReviewRequestSentAt is null
           && SettledAt is { } settledAt
           && today > CheckOut
           && today.DayNumber - ReviewRequestFrom(settledAt).DayNumber <= ReviewRequestDays
           && !Guest.IsAnonymized
           && CanBeReviewed(today);

    // * the UTC date of the settlement, a day off at most around midnight, which only moves the end of the window
    private DateOnly ReviewRequestFrom(DateTime settledAt)
    {
        var settledOn = DateOnly.FromDateTime(settledAt);
        return settledOn > CheckOut ? settledOn : CheckOut;
    }

    /// <summary>
    /// Records that the review e-mail was sent.
    /// </summary>
    /// <param name="sentAt">UTC moment it was sent</param>
    public void MarkReviewRequestSent(DateTime sentAt)
    {
        if (ReviewRequestSentAt is not null)
            throw new InvalidOperationException("The review e-mail of this booking was already sent.");

        ReviewRequestSentAt = sentAt;
    }

    /// <summary>
    /// The review e-mail could not be sent after all, so the next run tries again.
    /// </summary>
    public void UndoReviewRequestSent() => ReviewRequestSentAt = null;

    /// <summary>
    /// Entity Framework Core Constructor
    /// </summary>
    private Booking()
    {
    }

    /// <param name="language">site language of the guest, must be supported, english when not given</param>
    /// <param name="source">channel through which a manual booking was received, null for regular website bookings</param>
    /// <param name="paymentOption">payment arrangement agreed when creating the booking, defaults to Stripe</param>
    public Booking(string bookingNumber, Guest guest, DateOnly checkIn, DateOnly checkOut, int adults,
        string language = Common.Language.Default, string? source = null,
        BookingPaymentOption paymentOption = BookingPaymentOption.Stripe)
    {
        BookingNumber = Guard.Against.NullOrWhiteSpace(bookingNumber).Trim();
        Guest = Guard.Against.Null(guest);
        Adults = Guard.Against.NegativeOrZero(adults);
        Language = Common.Language.EnsureSupported(language);
        Guard.Against.EnumOutOfRange(paymentOption);
        PaymentOption = paymentOption;
        ChangeDates(checkIn, checkOut);

        if (!string.IsNullOrWhiteSpace(source))
        {
            var trimmedSource = source.Trim();
            if (trimmedSource.Length > SourceMaxLength)
                throw new ArgumentException($"The source can't be longer than {SourceMaxLength} characters.", nameof(source));

            Source = trimmedSource;
        }
    }

    public void ChangeDates(DateOnly checkIn, DateOnly checkOut)
    {
        if (checkOut <= checkIn)
            throw new ArgumentException("Check-out must be after check-in.", nameof(checkOut));

        CheckIn = checkIn;
        CheckOut = checkOut;
    }

    /// <summary>
    /// keeps on the booking the name, phone and address typed for it, the guest itself stays as it is.
    /// <para>
    /// Why: the booking form is anonymous and proves nobody owns the email, so it may not change an existing guest
    /// (GDPR art. 5(1)(d), art. 32). But what was typed is still needed: the bill must name the customer of this
    /// booking (VAT directive art. 226(5)), and the admin must be able to reach the person who booked. A record of what
    /// was given at booking time stays accurate even if the person moves later, it is a record of that booking.
    /// </para>
    /// </summary>
    public void RecordBooker(string name, string phone, GuestAddress address)
    {
        // ! a settled bill was issued, what it shows can't change anymore
        if (IsSettled)
            throw new InvalidOperationException("The bill is settled, the booker can't change anymore.");

        Guard.Against.Null(address);
        BilledName = Guard.Against.NullOrWhiteSpace(name).Trim();
        ContactPhone = Guard.Against.NullOrWhiteSpace(phone).Trim();
        BilledAddressLine1 = address.AddressLine1;
        BilledAddressLine2 = address.AddressLine2;
        BilledCountry = address.Country;
    }

    /// <summary>
    /// erases what was typed for this booking when the guest asks to be erased (GDPR art. 17).
    /// The phone always goes, it is not on a bill. The name and address stay when the bill must be kept 10 years
    /// (art. 17(3)(b), a legal obligation), the caller decides that with <see cref="NeedsGuestForBilling"/>.
    /// </summary>
    public void ForgetBooker(bool keepForBilling)
    {
        ContactPhone = null;
        if (keepForBilling)
            return;

        BilledName = null;
        BilledAddressLine1 = null;
        BilledAddressLine2 = null;
        BilledCountry = null;
    }

    public void SetRemarks(string? remarks)
    {
        var trimmed = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim();
        if (trimmed?.Length > RemarksMaxLength)
            throw new ArgumentException($"Remarks can't be longer than {RemarksMaxLength} characters.", nameof(remarks));
        Remarks = trimmed;
    }

    /// <summary>
    /// Adds a room to the booking, the price per night is copied from the rate at booking time.
    /// </summary>
    /// <param name="vatPercentage">VAT pct included in the price per night, 0 when VAT is off</param>
    public BookingRoom AddRoom(Room room, Rate rate, decimal? pricePerNight = null, decimal vatPercentage = 0m)
    {
        Guard.Against.Null(room);
        Guard.Against.Null(rate);

        // ! the rate belongs to the type, so any room of that type can be booked with it
        if (rate.RoomType != room.RoomType)
            throw new ArgumentException("The rate does not belong to the type of the room.", nameof(rate));

        if (_rooms.Any(x => x.Room == room))
            throw new ArgumentException("The room is already part of this booking.", nameof(room));

        var bookingRoom = new BookingRoom(this, room, rate, pricePerNight ?? rate.PricePerNight, vatPercentage);
        _rooms.Add(bookingRoom);
        return bookingRoom;
    }

    /// <summary>
    /// Cancels one or more rooms and records the refund of each when it is decided, cancelling all rooms cancels the booking.
    /// Everything is checked first, so a refused cancellation changes nothing.
    /// The rooms with their <see cref="Room"/> and the payments must be loaded.
    /// BookingService.CancelAsync checks the same rules first to return a Result, keep both in sync.
    /// </summary>
    /// <param name="rooms">rooms to cancel with their refund</param>
    /// <param name="cancelledAt">moment of the cancellation</param>
    /// <param name="reason">why, stored on each room of this cancellation</param>
    /// <param name="adults">new nb of guests of the remaining rooms, null keeps the current nb</param>
    public void CancelRooms(IReadOnlyCollection<RoomCancellation> rooms, DateTime cancelledAt, string reason, int? adults = null)
    {
        Guard.Against.Null(rooms);

        // a settled bill is final, cancelling would make it wrong
        if (IsSettled)
            throw new InvalidOperationException("A settled booking can't be cancelled.");

        Guard.Against.NullOrWhiteSpace(reason);

        if (rooms.Count == 0)
            throw new ArgumentException("Select at least one room to cancel.", nameof(rooms));

        if (rooms.Select(x => x.Room).Distinct().Count() != rooms.Count)
            throw new ArgumentException("A room can only be cancelled once.", nameof(rooms));

        foreach (var (room, refund) in rooms)
        {
            if (!_rooms.Contains(room) || room.IsDeleted)
                throw new ArgumentException("The room is not part of this booking.", nameof(rooms));

            if (room.IsCancelled)
                throw new InvalidOperationException("The room is already cancelled.");

            // null, the admin decides later with DecideRefund
            if (refund is not { } amount)
                continue;

            Guard.Against.Negative(amount);

            if (amount > room.DiscountedTotal)
                throw new ArgumentException("The refund can't be more than the price of the room.", nameof(rooms));
        }

        if (RefundedAmount + rooms.Sum(x => x.RefundAmount ?? 0m) > PaidAmount)
            throw new ArgumentException("The refunds can't be more than the amount paid.", nameof(rooms));

        var remaining = ActiveRooms.Where(x => rooms.All(c => c.Room != x)).ToList();

        // ! with no rooms left the nb of guests is only history, nobody has to fit anywhere anymore
        if (remaining.Count > 0)
        {
            var guests = Guard.Against.NegativeOrZero(adults ?? Adults);

            if (guests > remaining.Sum(x => x.Room.RoomType.MaxGuests))
                throw new ArgumentException("The guests don't fit in the remaining rooms.", nameof(adults));

            Adults = guests;
        }

        var trimmedReason = reason.Trim();
        foreach (var (room, refund) in rooms)
            room.Cancel(cancelledAt, trimmedReason, refund);
    }

    /// <summary>
    /// The guest can cancel a room until the day before check-in (estate time), never on the check-in day itself,
    /// as long as the room isn't cancelled yet and the bill isn't settled. Non-refundable rooms can be cancelled too,
    /// how much money comes back is RefundCalculator's job, not this rule's.
    /// </summary>
    public bool CanGuestCancel(BookingRoom room, DateOnly today)
    {
        Guard.Against.Null(room);

        // ! a room of another booking is a bug in the caller, not a guest situation
        if (!_rooms.Contains(room) || room.IsDeleted)
            throw new ArgumentException("The room is not part of this booking.", nameof(room));

        return !room.IsCancelled && !IsSettled && today < CheckIn;
    }

    /// <summary>
    /// Decides the refund of a cancelled room that still waits for it, eg one the guest cancelled online.
    /// The policy only gives a recommendation, the admin can choose any amount the guest paid and that isn't refunded yet.
    /// The rooms and the payments must be loaded.
    /// BookingService.DecideRefundAsync checks the same rules first to return a Result, keep both in sync.
    /// </summary>
    /// <param name="room">cancelled room of this booking without a decided refund</param>
    /// <param name="amount">refund the admin decided on, 0 means no refund</param>
    public void DecideRefund(BookingRoom room, decimal amount)
    {
        Guard.Against.Null(room);

        if (!_rooms.Contains(room) || room.IsDeleted)
            throw new ArgumentException("The room is not part of this booking.", nameof(room));

        if (!room.NeedsRefundDecision)
            throw new InvalidOperationException("This room has no refund to decide.");

        Guard.Against.Negative(amount);

        if (amount > room.DiscountedTotal)
            throw new ArgumentException("The refund can't be more than the price of the room.", nameof(amount));

        if (RefundedAmount + amount > PaidAmount)
            throw new ArgumentException("The refunds can't be more than the amount paid.", nameof(amount));

        room.SetRefund(amount);
    }

    /// <summary>closes the bill, it can be settled before everything is paid and payments stay recorded by the admin</summary>
    public void Settle(DateTime settledAt)
    {
        if (IsCancelled)
            throw new InvalidOperationException("A cancelled booking can't be settled.");

        // ! a settled bill is final, settling it again would change its date
        if (IsSettled)
            throw new InvalidOperationException("The booking is already settled.");

        // ! the decision changes what the guest pays for the cancelled room, so it comes before the bill is closed
        if (_rooms.Any(x => !x.IsDeleted && x.NeedsRefundDecision))
            throw new InvalidOperationException("The refund of a cancelled room still has to be decided.");

        SettledAt = settledAt;

        // ! an erased guest has nothing left to copy, the copy made before (settle or erasure) stays
        if (!Guest.IsAnonymized)
            KeepGuestForBilling();
    }

    /// <summary>
    /// true when the booking carries a bill or money, so the law asks to keep who it was for 10 years:
    /// a paid payment (e.g. the deposit of a cancelled booking), or rooms that are not all cancelled (the bill of the stay)
    /// a booking cancelled without any payment keeps nothing
    /// ! the rooms and the payments must be loaded
    /// </summary>
    public bool NeedsGuestForBilling => PaidAmount > 0 || !IsCancelled;

    /// <summary>
    /// copies the name and address of the guest on the booking, settling does it and so does erasing the guest,
    /// so a bill still open or a payment of a cancelled booking keeps them after the erasure.
    /// ! only when the booking has no copy yet: a booking keeps what was typed for it (<see cref="RecordBooker"/>),
    /// copying the guest over it would put the first booker of that email on someone else's bill
    /// </summary>
    public void KeepGuestForBilling()
    {
        if (BilledName is not null)
            return;

        if (Guest.IsAnonymized)
            throw new InvalidOperationException("The guest is erased, there is nothing left to copy.");

        BilledName = Guest.Name;
        BilledAddressLine1 = Guest.Address.AddressLine1;
        BilledAddressLine2 = Guest.Address.AddressLine2;
        BilledCountry = Guest.Address.Country;
    }

    /// <summary>
    /// reopens a settled bill so a mistake can be corrected, it can be settled again afterwards,
    /// the copy of the guest stays, it is the only one left once the guest is erased
    /// </summary>
    public void UndoSettlement()
    {
        if (!IsSettled)
            throw new InvalidOperationException("The booking is not settled.");

        SettledAt = null;
    }

    /// <summary>
    /// Max length of <see cref="BookingRoom.RefundNote"/>.
    /// </summary>
    public const int RefundNoteMaxLength = 500;

    /// <summary>
    /// Records that the refund of a cancelled room was paid back by hand.
    /// The amount defaults to the decided refund in the UI but can differ, eg when the admin agreed on another amount with the guest.
    /// The rooms and the payments must be loaded.
    /// BookingService.RecordRefundAsync checks the same rules first to return a Result, keep both in sync.
    /// </summary>
    /// <param name="room">cancelled room of this booking with an open refund</param>
    /// <param name="paidOn">day the refund was paid</param>
    /// <param name="amount">what was actually paid back</param>
    /// <param name="note">optional, eg the Stripe refund id</param>
    public void RecordRefundPayment(BookingRoom room, DateOnly paidOn, decimal amount, string? note = null)
    {
        Guard.Against.Null(room);

        if (!_rooms.Contains(room) || room.IsDeleted)
            throw new ArgumentException("The room is not part of this booking.", nameof(room));

        if (!room.IsCancelled)
            throw new InvalidOperationException("Only the refund of a cancelled room can be paid.");

        if (!(room.RefundAmount > 0))
            throw new InvalidOperationException("No refund was decided for this room.");

        if (room.IsRefundPaid)
            throw new InvalidOperationException("The refund of this room is already paid.");

        Guard.Against.NegativeOrZero(amount);

        if (amount > room.DiscountedTotal)
            throw new ArgumentException("The refund can't be more than the price of the room.", nameof(amount));

        // ! the decided amount of this room is replaced by the paid amount
        if (RefundedAmount - room.EffectiveRefund + amount > PaidAmount)
            throw new ArgumentException("The refunds can't be more than the amount paid.", nameof(amount));

        var trimmedNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (trimmedNote?.Length > RefundNoteMaxLength)
            throw new ArgumentException($"The note can't be longer than {RefundNoteMaxLength} characters.", nameof(note));

        room.MarkRefundPaid(paidOn, amount, trimmedNote);
    }

    /// <summary>
    /// Undoes a refund payment recorded by mistake, the refund of the room is open again with its decided amount.
    /// Refused when the decided amount no longer fits in what was paid, eg when another room got the rest in the meantime.
    /// The rooms and the payments must be loaded.
    /// BookingService.UndoRefundAsync checks the same rules first to return a Result, keep both in sync.
    /// </summary>
    public void UndoRefundPayment(BookingRoom room)
    {
        Guard.Against.Null(room);

        if (!_rooms.Contains(room) || room.IsDeleted)
            throw new ArgumentException("The room is not part of this booking.", nameof(room));

        if (!room.IsRefundPaid)
            throw new InvalidOperationException("The refund of this room is not paid.");

        // ! the paid amount of this room is replaced by its decided amount again
        if (RefundedAmount - room.EffectiveRefund + (room.RefundAmount ?? 0m) > PaidAmount)
            throw new InvalidOperationException("Undoing would make the refunds more than the amount paid.");

        room.UndoRefundPaid();
    }

    public Payment AddPayment(decimal amount, string? stripeCheckoutSession = null, string? stripeCheckoutUrl = null)
    {
        var payment = new Payment(this, amount, stripeCheckoutSession, stripeCheckoutUrl);
        _payments.Add(payment);
        return payment;
    }

    /// <summary>
    /// Reason stored on the rooms given back by <see cref="ExpirePaymentLink"/>.
    /// </summary>
    public const string PaymentLinkExpiredReason = "The payment link expired without payment.";

    /// <summary>
    /// The e-mailed link of <paramref name="payment"/> ran out without being paid.
    /// When the link held the rooms (see <see cref="LinkHoldsRooms"/>) they are cancelled without refund and free again.
    /// Any other booking keeps its rooms, only the link stops.
    /// Removing the payment and expiring the Stripe session is the caller's job.
    /// The rooms and the payments must be loaded.
    /// </summary>
    /// <returns>true when the rooms were given back</returns>
    public bool ExpirePaymentLink(Payment payment, DateTime now)
    {
        Guard.Against.Null(payment);

        if (!_payments.Contains(payment) || payment.IsDeleted)
            throw new ArgumentException("The payment is not part of this booking.", nameof(payment));

        if (payment.IsPaid)
            throw new InvalidOperationException("A paid link doesn't expire.");

        if (payment.LinkExpiresAt is not { } expiresAt || expiresAt > now)
            throw new InvalidOperationException("The link is still valid.");

        if (!LinkHoldsRooms(now))
            return false;

        CancelRooms(ActiveRooms.Select(x => new RoomCancellation(x, 0m)).ToList(), now, PaymentLinkExpiredReason);
        return true;
    }

    /// <summary>
    /// True when the rooms only stay booked if an e-mailed payment link gets paid: an online booking (Stripe)
    /// with nothing paid yet, whose stay hasn't started. The rooms are then freed when the link runs out.
    /// A pay on site or not yet paid booking keeps its rooms, eg a link for an extra must not cancel the stay,
    /// a single euro paid means the guest committed, and a started stay is never ended by a link.
    /// The rooms and the payments must be loaded.
    /// </summary>
    public bool LinkHoldsRooms(DateTime now)
        => PaymentOption == BookingPaymentOption.Stripe
            && !IsCancelled
            && !IsSettled
            && PaidAmount == 0
            && ActiveRooms.Count > 0
            && CheckIn > DateOnly.FromDateTime(now);

    /// <summary>
    /// How long the rooms of an unpaid website booking stay held, see <see cref="ReleaseUnpaidHold"/>.
    /// Without it anyone could block every room by booking without paying.
    /// </summary>
    public static readonly TimeSpan UnpaidHold = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Reason stored on the rooms given back by <see cref="ReleaseUnpaidHold"/>.
    /// </summary>
    public const string UnpaidHoldExpiredReason = "The booking was not paid in time.";

    /// <summary>
    /// True when a website booking (no <see cref="Source"/>) is still unpaid <see cref="UnpaidHold"/> after it was made.
    /// A booking with an e-mailed payment link waits for that link instead, see <see cref="ExpirePaymentLink"/>.
    /// The rooms and the payments must be loaded.
    /// </summary>
    // ponytail: a booking that checks in today is never released (LinkHoldsRooms needs CheckIn > today),
    // so an unpaid same-day booking keeps its rooms all day; release it too if that gets abused
    public bool UnpaidHoldExpired(DateTime now)
        => Source is null
            && CreatedAt + UnpaidHold <= now
            && LinkHoldsRooms(now)
            && !_payments.Any(x => !x.IsDeleted && x.LinkExpiresAt is not null);

    /// <summary>
    /// Cancels the rooms of a website booking that wasn't paid in time, without refund, so they are free again.
    /// Expiring its Stripe sessions and removing the unpaid payments is the caller's job.
    /// The rooms and the payments must be loaded.
    /// </summary>
    public void ReleaseUnpaidHold(DateTime now)
    {
        if (!UnpaidHoldExpired(now))
            throw new InvalidOperationException("The booking is not an expired unpaid hold.");

        CancelRooms(ActiveRooms.Select(x => new RoomCancellation(x, 0m)).ToList(), now, UnpaidHoldExpiredReason);
    }

    /// <summary>
    /// Records a payment the guest made on site, eg cash at the desk, it counts as paid right away.
    /// Whether it fits the open balance is checked by the BillingService, the booking doesn't know its bill lines' fees.
    /// The rooms must be loaded, <see cref="IsCancelled"/> is derived from them.
    /// </summary>
    public Payment RecordPayment(decimal amount, PaymentMethod method, DateTime paidAt, string? reference = null)
    {
        if (IsCancelled)
            throw new InvalidOperationException("No payment can be recorded on a cancelled booking.");

        // a settled bill is closed, the admin records the payments before settling
        if (IsSettled)
            throw new InvalidOperationException("No payment can be recorded on a settled booking.");

        var payment = new Payment(this, amount, method, paidAt, reference);
        _payments.Add(payment);
        return payment;
    }

    /// <summary>
    /// Adds a line to the bill, a free one or an extra service of the catalogue when <paramref name="extraServiceId"/> is set.
    /// The bill of a fully cancelled booking can't be changed.
    /// The rooms must be loaded, <see cref="IsCancelled"/> is derived from them.
    /// </summary>
    public BillLine AddBillLine(string description, int quantity, decimal unitPrice, decimal vatPercentage, int? extraServiceId = null)
    {
        if (IsCancelled)
            throw new InvalidOperationException("The bill of a cancelled booking can't be changed.");

        if (IsSettled)
            throw new InvalidOperationException("The bill of a settled booking can't be changed.");

        var line = new BillLine(this, description, quantity, unitPrice, vatPercentage, extraServiceId);
        _billLines.Add(line);
        return line;
    }

    /// <summary>
    /// Applies a promotion code with specific discount amounts per room.
    /// </summary>
    public void ApplyPromotionCode(PromotionCode promo, IEnumerable<(BookingRoom Room, decimal Discount)> roomDiscounts)
    {
        Guard.Against.Null(promo);
        Guard.Against.Null(roomDiscounts);

        PromotionCode = promo;
        PromotionCodeId = promo.Id == 0 ? null : promo.Id;
        AppliedPromotionCode = promo.Code;

        foreach (var (room, discount) in roomDiscounts)
        {
            if (!_rooms.Contains(room))
                throw new ArgumentException("The room is not part of this booking.", nameof(roomDiscounts));
            room.ApplyDiscount(discount);
        }
    }

    /// <summary>
    /// Applies a promotion code and distributes its discount across active rooms.
    /// </summary>
    public void ApplyPromotionCode(PromotionCode promo, decimal discount)
    {
        Guard.Against.Null(promo);
        Guard.Against.Negative(discount);

        if (_rooms.Count == 1)
        {
            ApplyPromotionCode(promo, [(_rooms[0], discount)]);
            return;
        }

        var active = ActiveRooms;
        if (active.Count == 0)
        {
            PromotionCode = promo;
            PromotionCodeId = promo.Id == 0 ? null : promo.Id;
            AppliedPromotionCode = promo.Code;
            return;
        }

        var totalActive = active.Sum(r => r.TotalPrice);
        var distributed = new List<(BookingRoom, decimal)>();
        var remaining = discount;
        for (var i = 0; i < active.Count; i++)
        {
            var r = active[i];
            var d = i == active.Count - 1
                ? remaining
                : (totalActive > 0 ? Math.Round(discount * (r.TotalPrice / totalActive), 2, MidpointRounding.AwayFromZero) : 0m);
            distributed.Add((r, d));
            remaining -= d;
        }
        ApplyPromotionCode(promo, distributed);
    }
}
