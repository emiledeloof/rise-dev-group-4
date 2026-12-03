using Microsoft.Extensions.DependencyInjection;
using Rise.Shared.Bookings;
using Rise.Shared.Guests;

namespace Rise.Client.Bookings;

/// <summary>
/// the booking the guest is putting together, kept in the browser until "Pay now"
/// filled step by step by the results page, the guest form and read by the overview
/// registered as scoped in Program.cs, in wasm that means one per browser tab
/// the guest's progress is also kept in the sessionStorage of the tab (<see cref="IBookingDraftStore"/>),
/// so a reload or a detour to another page doesn't lose it, a closed tab does
/// the admin flows (price simulation, manual booking) stay in memory only
/// </summary>
public class BookingDraft
{
    private readonly IBookingDraftStore? _store;

    /// <summary>
    /// a draft in memory only, eg for the tests
    /// </summary>
    public BookingDraft()
    {
    }

    /// <summary>
    /// picks up the progress saved in the browser tab, the one DI uses
    /// </summary>
    public BookingDraft(IBookingDraftStore store)
    {
        _store = store;
        Restore(store.Load());
    }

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
    /// what is typed in the guest form before it is submitted, so it is still there after a detour, null when nothing is typed
    /// </summary>
    public GuestRequest.Create? GuestInProgress { get; private set; }

    /// <summary>
    /// true when an admin is simulating a booking to calculate a price quote without creating a booking
    /// </summary>
    public bool IsSimulation { get; private set; }

    /// <summary>
    /// custom net prices per night (excl. VAT) entered by an admin, keyed by room id
    /// </summary>
    private readonly Dictionary<int, decimal> _netPriceOverrides = [];

    /// <summary>
    /// explicit VAT percentage from admin settings when loaded, null falls back to inferring from room prices
    /// </summary>
    private decimal? _vatPercentage;

    /// <summary>
    /// remarks the guest typed, null until set
    /// </summary>
    public string? Remarks { get; private set; }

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
    /// true when an admin overrode the net price of at least one room
    /// </summary>
    public bool HasPriceOverrides => _netPriceOverrides.Count > 0;

    /// <summary>
    /// effective total of all picked rooms for the whole stay
    /// </summary>
    public decimal RoomsTotal => Rooms.Sum(EffectiveTotalPriceOf);

    /// <summary>
    /// total of all picked extras for the whole stay
    /// </summary>
    public decimal ExtrasTotal => Extras.Sum(e => e.TotalPrice);

    /// <summary>
    /// VAT percentage applied to room prices, 0 when VAT is off
    /// </summary>
    public decimal EffectiveVatPercentage
    {
        get
        {
            if (_vatPercentage.HasValue)
                return _vatPercentage.Value;

            var roomWithVat = Rooms.FirstOrDefault(r => r.TotalPriceExclVat is > 0m);
            if (roomWithVat?.TotalPriceExclVat is { } excl and > 0m)
                return Math.Round(((roomWithVat.TotalPrice / excl) - 1m) * 100m, 2, MidpointRounding.AwayFromZero);

            return 0m;
        }
    }

    /// <summary>
    /// original total of all picked rooms and extras before any admin price override
    /// </summary>
    public decimal OriginalTotal => Rooms.Sum(r => r.TotalPrice) + Extras.Sum(e => e.TotalPrice);

    /// <summary>
    /// subtotal of all the picked rooms (using any admin price overrides) and extras for the whole stay before promotion discount
    /// </summary>
    public decimal Subtotal => Rooms.Sum(EffectiveTotalPriceOf) + Extras.Sum(e => e.TotalPrice);

    /// <summary>
    /// total of all the picked rooms (using any admin price overrides) and extras for the whole stay after promotion discount
    /// </summary>
    public decimal Total => Math.Max(0m, Subtotal - PromotionDiscount);

    /// <summary>
    /// sum of the net room prices (excl. VAT) for the whole stay, taking any admin price overrides into account
    /// </summary>
    public decimal RoomsNetTotal => Rooms.Sum(EffectiveTotalPriceExclVatOf);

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
        Persist();
    }

    /// <summary>
    /// removes any applied promotion code
    /// </summary>
    public void RemovePromotion()
    {
        AppliedPromotionCode = null;
        PromotionDiscount = 0m;
        Persist();
    }

    /// <summary>
    /// true when the prices include VAT, the server only sends a VAT-exclusive amount when VAT is enabled and above 0
    /// </summary>
    public bool IncludesVat => Rooms.Any(r => r.TotalPriceExclVat is not null) || _vatPercentage is > 0m;

    /// <summary>
    /// VAT-exclusive total of all picked rooms when VAT applies, null otherwise
    /// </summary>
    public decimal? RoomsTotalExclVat => IncludesVat ? RoomsNetTotal : null;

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
    /// results page of the stay of the draft, same dates, guests and nb of rooms as the search
    /// used by the links back to the rooms on the extras, guest and overview pages
    /// </summary>
    public string ResultsUrl =>
        $"/search/results?checkIn={CheckIn:yyyy-MM-dd}&checkOut={CheckOut:yyyy-MM-dd}&adults={Adults}&rooms={Rooms.Count}";

    /// <summary>
    /// stores the stay and the picked rooms, called by the continue btn of the results page
    /// </summary>
    public void SetRooms(DateOnly checkIn, DateOnly checkOut, int adults, IEnumerable<DraftRoom> rooms)
    {
        CheckIn = checkIn;
        CheckOut = checkOut;
        Adults = adults;
        Rooms = rooms.ToList();
        // drop overrides for rooms that are no longer part of the selection
        var roomIds = Rooms.Select(r => r.RoomId).ToHashSet();
        foreach (var removedId in _netPriceOverrides.Keys.Where(id => !roomIds.Contains(id)).ToList())
            _netPriceOverrides.Remove(removedId);

        RemovePromotion();
        Persist();
    }

    /// <summary>
    /// stores the VAT setting loaded by the admin overview so overridden net prices apply the exact VAT percentage
    /// </summary>
    public void SetVatSettings(bool isVatEnabled, decimal vatPercentage)
    {
        _vatPercentage = isVatEnabled && vatPercentage > 0m ? vatPercentage : 0m;
    }

    /// <summary>
    /// returns the custom net price per night for a room, or null when using the calculated rate price
    /// </summary>
    public decimal? GetNetPriceOverride(int roomId)
        => _netPriceOverrides.TryGetValue(roomId, out var price) ? price : null;

    /// <summary>
    /// overrides the calculated net price per night (excl. VAT) of a picked room, or clears it when null
    /// </summary>
    public void SetNetPriceOverride(int roomId, decimal? netPricePerNight)
    {
        if (Rooms.All(r => r.RoomId != roomId))
            throw new ArgumentException("The room is not part of the booking draft.", nameof(roomId));

        if (netPricePerNight is null)
        {
            _netPriceOverrides.Remove(roomId);
            return;
        }

        if (netPricePerNight.Value <= 0m)
            throw new ArgumentOutOfRangeException(nameof(netPricePerNight), "The custom net price must be greater than zero.");

        _netPriceOverrides[roomId] = RoundToCents(netPricePerNight.Value);
    }

    /// <summary>
    /// calculated net price per night (excl. VAT) before any admin override
    /// </summary>
    public decimal OriginalNetPricePerNightOf(DraftRoom room)
    {
        if (room.TotalPriceExclVat is { } excl && Nights > 0)
            return RoundToCents(excl / Nights);

        return room.PricePerNight;
    }

    /// <summary>
    /// effective price per night (incl. VAT when enabled), applying any admin net price override
    /// </summary>
    public decimal EffectivePricePerNightOf(DraftRoom room)
    {
        if (_netPriceOverrides.TryGetValue(room.RoomId, out var customNet))
        {
            var vat = EffectiveVatPercentage;
            return vat > 0m
                ? RoundToCents(customNet * (1m + vat / 100m))
                : customNet;
        }

        return room.PricePerNight;
    }

    /// <summary>
    /// effective total price for the whole stay (incl. VAT when enabled)
    /// </summary>
    public decimal EffectiveTotalPriceOf(DraftRoom room)
        => _netPriceOverrides.ContainsKey(room.RoomId)
            ? EffectivePricePerNightOf(room) * Nights
            : room.TotalPrice;

    /// <summary>
    /// effective total net price for the whole stay (excl. VAT)
    /// </summary>
    public decimal EffectiveTotalPriceExclVatOf(DraftRoom room)
    {
        if (_netPriceOverrides.TryGetValue(room.RoomId, out var customNet))
            return RoundToCents(customNet * Nights);

        return room.TotalPriceExclVat ?? room.TotalPrice;
    }

    private static decimal RoundToCents(decimal amount)
        => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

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
        Persist();
    }

    /// <summary>
    /// stores the guest details, called by the guest form
    /// </summary>
    public void SetGuest(GuestRequest.Create guest)
    {
        Guest = guest;
        GuestInProgress = null;
        Persist();
    }

    /// <summary>
    /// keeps what is typed in the guest form while it is not submitted yet, called on every changed field
    /// </summary>
    public void KeepGuestForm(GuestRequest.Create form)
    {
        GuestInProgress = DraftGuest.From(form).ToRequest();
        Persist();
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
    /// ends any active price simulation when navigating to a regular booking flow from shared navigation
    /// </summary>
    public static void EndSimulationIfActive(IServiceProvider serviceProvider)
        => serviceProvider.GetService<BookingDraft>()?.EndSimulation();

    /// <summary>
    /// stores the special requests/remarks entered by the guest
    /// </summary>
    public void SetRemarks(string? remarks)
    {
        Remarks = remarks;
        Persist();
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
        GuestInProgress = null;
        IsSimulation = false;
        _netPriceOverrides.Clear();
        _vatPercentage = null;
        Remarks = null;
        Source = null;
        PaymentOption = BookingPaymentOptions.Stripe;
        RemovePromotion();
        // ! after the booking is saved the guest's details must not stay in the browser
        _store?.Remove();
        Changed?.Invoke();
    }

    /// <summary>
    /// the progress worth keeping in the browser, null for the admin flows or when no room is picked yet
    /// </summary>
    public BookingDraftSnapshot? ToSnapshot()
    {
        if (IsSimulation || IsManualBooking || !HasRooms)
            return null;

        return new BookingDraftSnapshot(
            BookingDraftSnapshot.CurrentVersion,
            CheckIn!.Value,
            CheckOut!.Value,
            Adults,
            Rooms,
            Extras,
            Guest is null ? null : DraftGuest.From(Guest),
            GuestInProgress is null ? null : DraftGuest.From(GuestInProgress),
            Remarks,
            AppliedPromotionCode,
            PromotionDiscount);
    }

    // a simulation or manual booking started in the same tab removes the guest's progress
    private void Persist()
    {
        if (_store is null)
            return;

        if (ToSnapshot() is { } snapshot)
            _store.Save(snapshot);
        else
            _store.Remove();
    }

    /// <summary>
    /// a stay that already started can't be booked anymore, that progress is dropped
    /// </summary>
    private void Restore(BookingDraftSnapshot? snapshot)
    {
        if (snapshot is null)
            return;

        if (snapshot.CheckIn < DateOnly.FromDateTime(DateTime.Today) || snapshot.CheckOut <= snapshot.CheckIn || snapshot.Rooms.Count == 0)
        {
            _store?.Remove();
            return;
        }

        CheckIn = snapshot.CheckIn;
        CheckOut = snapshot.CheckOut;
        Adults = snapshot.Adults;
        Rooms = snapshot.Rooms.ToList();
        Extras = snapshot.Extras.ToList();
        Guest = snapshot.Guest?.ToRequest();
        GuestInProgress = snapshot.GuestInProgress?.ToRequest();
        Remarks = snapshot.Remarks;
        AppliedPromotionCode = snapshot.PromotionCode;
        PromotionDiscount = snapshot.PromotionDiscount;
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
            Rooms = Rooms.Select(r => new BookingRequest.Create.RoomSelection
            {
                RoomId = r.RoomId,
                RateId = r.RateId,
                CustomNetPricePerNight = GetNetPriceOverride(r.RoomId),
            }).ToList(),
            Extras = Extras.Select(e => new BookingRequest.Create.ExtraSelection { ExtraServiceId = e.ExtraServiceId, Quantity = e.Quantity }).ToList(),
            Remarks = Remarks,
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