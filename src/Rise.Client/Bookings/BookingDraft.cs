using Rise.Shared.Bookings;
using Rise.Shared.Guests;

namespace Rise.Client.Bookings;

/// <summary>
/// the booking the guest is putting together, kept in the browser until "Pay now"
/// filled step by step by the results page, the guest form and read by the overview
/// registered as scoped in Program.cs, in wasm that means one per browser tab
/// it lives in memory only, a page refresh empties it and the pages send the guest back to the search
/// </summary>
public class BookingDraft
{
    /// <summary>
    /// raised when simulation mode starts or the draft is cleared so banners can update in place
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// arrival date of the stay
    /// </summary>
    public DateOnly? CheckIn { get; private set; }

    /// <summary>
    /// departure date of the stay
    /// </summary>
    public DateOnly? CheckOut { get; private set; }

    /// <summary>
    /// nb of guests chosen in the search, 0 until the rooms are picked
    /// </summary>
    public int Adults { get; private set; }

    /// <summary>
    /// rooms the guest picked with their rate, prices are only for display, the server calculates them again
    /// </summary>
    public IReadOnlyList<DraftRoom> Rooms { get; private set; } = [];

    /// <summary>
    /// extras picked on the extras page, eg breakfast, only possible together with a room
    /// </summary>
    public IReadOnlyList<DraftExtra> Extras { get; private set; } = [];

    /// <summary>
    /// details entered on the guest form, null until the form is submitted
    /// </summary>
    public GuestRequest.Create? Guest { get; private set; }

    /// <summary>
    /// true when an admin is simulating a booking to calculate a price quote without creating a booking
    /// </summary>
    public bool IsSimulation { get; private set; }

    /// <summary>
    /// channel entered by the admin when starting a manual booking (e.g. Phone, E-mail), null for regular website bookings
    /// </summary>
    public string? Source { get; private set; }

    /// <summary>
    /// true when the admin started a manual booking from the admin booking list
    /// </summary>
    public bool IsManualBooking => !string.IsNullOrWhiteSpace(Source);

    /// <summary>
    /// payment option chosen by the admin for a manual booking, defaults to Stripe
    /// </summary>
    public string PaymentOption { get; private set; } = BookingPaymentOptions.Stripe;

    /// <summary>
    /// nb of nights of the stay, 0 when the dates are missing
    /// </summary>
    public int Nights => CheckIn is { } checkIn && CheckOut is { } checkOut ? checkOut.DayNumber - checkIn.DayNumber : 0;

    /// <summary>
    /// total of all picked rooms for the whole stay
    /// </summary>
    public decimal RoomsTotal => Rooms.Sum(r => r.TotalPrice);

    /// <summary>
    /// total of all picked extras for the whole stay
    /// </summary>
    public decimal ExtrasTotal => Extras.Sum(e => e.TotalPrice);

    /// <summary>
    /// subtotal of all the picked rooms and extras for the whole stay before promotion discount
    /// </summary>
    public decimal Subtotal => RoomsTotal + ExtrasTotal;

    /// <summary>
    /// total of all the picked rooms and extras for the whole stay after promotion discount
    /// </summary>
    public decimal Total => Math.Max(0m, Subtotal - PromotionDiscount);

    /// <summary>
    /// applied promotion code if any
    /// </summary>
    public string? AppliedPromotionCode { get; private set; }

    /// <summary>
    /// promotion discount amount if any
    /// </summary>
    public decimal PromotionDiscount { get; private set; }

    /// <summary>
    /// true when a promotion code has been applied
    /// </summary>
    public bool HasPromotion => !string.IsNullOrWhiteSpace(AppliedPromotionCode) && PromotionDiscount > 0;

    /// <summary>
    /// applies a promotion code and its discount amount
    /// </summary>
    public void ApplyPromotion(string code, decimal discount)
    {
        AppliedPromotionCode = code;
        PromotionDiscount = discount;
    }

    /// <summary>
    /// removes any applied promotion code
    /// </summary>
    public void RemovePromotion()
    {
        AppliedPromotionCode = null;
        PromotionDiscount = 0m;
    }

    /// <summary>
    /// true when the prices include VAT, the server only sends a VAT-exclusive amount when VAT is enabled and above 0
    /// </summary>
    public bool IncludesVat => Rooms.Any(r => r.TotalPriceExclVat is not null);

    /// <summary>
    /// VAT-exclusive total of all picked rooms when VAT applies, null otherwise
    /// </summary>
    public decimal? RoomsTotalExclVat => IncludesVat ? Rooms.Sum(r => r.TotalPriceExclVat ?? r.TotalPrice) : null;

    /// <summary>
    /// VAT portion included in the picked rooms when VAT applies, null otherwise
    /// </summary>
    public decimal? RoomsVatAmount => RoomsTotalExclVat is { } excl ? RoomsTotal - excl : null;

    /// <summary>
    /// true when the dates and at least one room are picked
    /// </summary>
    public bool HasRooms => CheckIn.HasValue && CheckOut.HasValue && Rooms.Count > 0;

    /// <summary>
    /// true when everything needed for the booking is there
    /// </summary>
    public bool IsComplete => HasRooms && Guest is not null;

    /// <summary>
    /// true when the overview page can be shown (guest details are skipped in simulation mode)
    /// </summary>
    public bool IsReadyForOverview => HasRooms && (IsSimulation || Guest is not null);

    /// <summary>
    /// stores the stay and the picked rooms, called by the continue btn of the results page
    /// </summary>
    public void SetRooms(DateOnly checkIn, DateOnly checkOut, int adults, IEnumerable<DraftRoom> rooms)
    {
        CheckIn = checkIn;
        CheckOut = checkOut;
        Adults = adults;
        Rooms = rooms.ToList();
        RemovePromotion();
    }

    /// <summary>true when the extra is already in the rate of every picked room, the guest would pay it twice</summary>
    public bool IsIncludedInEveryRoom(int extraServiceId)
        => Rooms.Count > 0 && Rooms.All(r => r.IncludedServiceIds?.Contains(extraServiceId) == true);

    /// <summary>
    /// stores the picked extras, called by the continue btn of the extras page
    /// </summary>
    public void SetExtras(IEnumerable<DraftExtra> extras)
    {
        if (!HasRooms)
            throw new InvalidOperationException("Extras can only be added together with a room.");

        Extras = extras.Where(e => e.Quantity > 0).ToList();
    }

    /// <summary>
    /// stores the guest details, called by the guest form
    /// </summary>
    public void SetGuest(GuestRequest.Create guest)
    {
        Guest = guest;
    }

    /// <summary>
    /// routes belonging to the active simulation flow; navigating anywhere else ends the simulation
    /// </summary>
    public static bool IsSimulationRoute(string? relativePath)
    {
        var path = (relativePath ?? string.Empty).Split('?', '#')[0].Trim('/');

        return path.Equals("search", StringComparison.OrdinalIgnoreCase)
            || path.Equals("search/results", StringComparison.OrdinalIgnoreCase)
            || path.Equals("booking/extras", StringComparison.OrdinalIgnoreCase)
            || path.Equals("booking/overview", StringComparison.OrdinalIgnoreCase)
            || (path.StartsWith("rooms/", StringComparison.OrdinalIgnoreCase) && path.Length > "rooms/".Length);
    }

    /// <summary>
    /// starts a fresh price simulation without creating a booking
    /// </summary>
    public void StartSimulation()
    {
        Clear();
        IsSimulation = true;
        Changed?.Invoke();
    }

    /// <summary>
    /// ends the simulation and clears any selected stay, rooms or extras
    /// </summary>
    public void EndSimulation()
    {
        if (!IsSimulation)
            return;

        Clear();
    }

    /// <summary>
    /// starts a fresh manual booking with the required booking source
    /// </summary>
    public void StartManualBooking(string source)
    {
        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("A booking source is required for a manual booking.", nameof(source));

        Clear();
        Source = source.Trim();
        PaymentOption = BookingPaymentOptions.Stripe;
    }

    /// <summary>
    /// sets the payment choice of the manual booking on the overview page
    /// </summary>
    public void SetPaymentOption(string paymentOption)
    {
        if (!BookingPaymentOptions.All.Contains(paymentOption))
            throw new ArgumentException("Please choose a valid payment option.", nameof(paymentOption));

        PaymentOption = paymentOption;
    }

    /// <summary>
    /// forgets everything, called once the booking is saved
    /// </summary>
    public void Clear()
    {
        CheckIn = null;
        CheckOut = null;
        Adults = 0;
        Rooms = [];
        Extras = [];
        Guest = null;
        IsSimulation = false;
        Source = null;
        PaymentOption = BookingPaymentOptions.Stripe;
        RemovePromotion();
        Changed?.Invoke();
    }

    /// <summary>
    /// the request sent to the api when the guest clicks "Pay now"
    /// </summary>
    public BookingRequest.Create ToCreateRequest()
    {
        if (IsSimulation)
            throw new InvalidOperationException("A simulated booking cannot be created.");

        if (!IsComplete)
            throw new InvalidOperationException("The booking draft is not complete.");

        return new BookingRequest.Create
        {
            CheckIn = CheckIn!.Value,
            CheckOut = CheckOut!.Value,
            Adults = Adults,
            Guest = Guest!,
            Source = Source,
            PaymentOption = PaymentOption,
            Rooms = Rooms.Select(r => new BookingRequest.Create.RoomSelection { RoomId = r.RoomId, RateId = r.RateId }).ToList(),
            Extras = Extras.Select(e => new BookingRequest.Create.ExtraSelection { ExtraServiceId = e.ExtraServiceId, Quantity = e.Quantity }).ToList(),
            PromotionCode = AppliedPromotionCode,
        };
    }
}

/// <summary>
/// one picked extra of the draft, Label is the summary text eg "Breakfast × 3 nights"
/// TotalPrice is only for display, the server calculates it again
/// </summary>
public record DraftExtra(int ExtraServiceId, string Label, int Quantity, decimal TotalPrice);

/// <summary>
/// one picked room of the draft with the rate the guest chose
/// TotalPrice is what the guest pays (incl. VAT when enabled)
/// TotalPriceExclVat comes from the server for information only, null when VAT is disabled or 0
/// IncludedServiceIds are the extras already in the rate, eg breakfast in a bed and breakfast package
/// </summary>
public record DraftRoom(
    int RoomId,
    string RoomName,
    int RateId,
    string RateName,
    string? RateDescription,
    decimal PricePerNight,
    decimal TotalPrice,
    string CancellationText,
    decimal? TotalPriceExclVat = null,
    IReadOnlyList<int>? IncludedServiceIds = null);