using Microsoft.AspNetCore.Components;
using Rise.Shared.Rooms;
using Rise.Shared.Search;
using Rise.Client.Bookings;
using Rise.Client.Components;
using Rise.Client.Common;
using System.Globalization;

namespace Rise.Client.Search;

/// <summary>
/// results page of the stay search, shows the rooms free for the chosen dates, guests and rooms
/// </summary>
public partial class Results : LocalizedComponentBase, IDisposable
{
    private static CultureInfo DateDisplayCulture =>
        OperatingSystem.IsBrowser() ? CultureInfo.CurrentCulture : CultureInfo.InvariantCulture;

    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();
        TextProvider.LanguageChanged += HandleLanguageChanged;
    }
    /// <summary>
    /// arrival date read from the url, eg ?checkIn=2026-10-14
    /// SupplyParameterFromQuery fills it automatically from the query string
    /// </summary>
    [SupplyParameterFromQuery] private DateOnly? CheckIn { get; set; }

    /// <summary>
    /// departure date read from the url, eg checkOut=2026-10-17
    /// </summary>
    [SupplyParameterFromQuery] private DateOnly? CheckOut { get; set; }

    /// <summary>
    /// number of adults read from the url, eg adults=2
    /// </summary>
    [SupplyParameterFromQuery] private int? Adults { get; set; }

    /// <summary>
    /// number of rooms read from the url, eg rooms=1
    /// </summary>
    [SupplyParameterFromQuery] private int? Rooms { get; set; }

    // dates, guests and rooms of the url grouped in a stay period
    private SearchRequest.StayPeriod Stay => new()
    {
        CheckIn = CheckIn,
        CheckOut = CheckOut,
        Adults = Adults ?? SearchRequest.StayPeriod.DefaultAdults,
        Rooms = Rooms ?? SearchRequest.StayPeriod.DefaultRooms,
        MaxCapacity = _totalCapacity,
        MaxRooms = _totalRooms,
    };

    // blazor service used to change page from the code, same as in Search/Index.razor.cs
    [Inject] public required NavigationManager Navigation { get; set; }

    // client RoomService registered in Program.cs, calls the availability endpoint
    [Inject] public required IRoomService RoomService { get; set; }

    // booking the guest is putting together, the continue btn stores the selection in it
    [Inject] public required BookingDraft Draft { get; set; }

    // room types with free rooms from the api, one card each, null while the page is still loading
    private IReadOnlyList<RoomDto.Available>? _rooms;
    private IReadOnlyList<RoomResponse.AlternativeStayPeriodDto> _alternativePeriods = [];
    private int? _totalCapacity;
    private int? _totalRooms;

    // msg shown when the api call fails, null when all is fine
    private string? _errorMessage;

    // room types the guest picked, key = id of the room type, value = chosen rate and nb of rooms of that type
    // one rate per type, all the rooms of the type picked by the guest are booked with it
    private readonly Dictionary<int, TypeSelection> _selection = [];

    /// <summary>rate and nb of rooms chosen for one room type</summary>
    private sealed record TypeSelection(int RateId, int Count);

    // computed Booking.com style recommendation based on available rooms and search criteria
    private RecommendedCombination? Recommendation =>
        RecommendedCombination.FindBest(_rooms, Stay.Adults, Stay.Rooms);

    // true when the current selection matches the recommended combination
    private bool IsRecommendationSelected =>
        Recommendation is not null && SelectionOf(Recommendation).SequenceEqual(_selection.OrderBy(s => s.Key));

    // the recommendation as a selection, sorted by type id so two selections can be compared
    private static IEnumerable<KeyValuePair<int, TypeSelection>> SelectionOf(RecommendedCombination recommendation)
        => recommendation.Items
            .GroupBy(item => item.Room.RoomTypeId)
            .OrderBy(group => group.Key)
            .Select(group => KeyValuePair.Create(group.Key, new TypeSelection(group.First().Rate.Id, group.Count())));

    /// <summary>
    /// runs when the page opens and each time the dates in the url change, checks the dates then loads the free rooms
    /// </summary>
    protected override async Task OnParametersSetAsync()
    {
        // the page is being left, eg continue went to the guest details, so nothing to load
        // without this the bunit tests loop forever, there is no router to close the page so the empty dates redirect again and again
        if (!Navigation.ToBaseRelativePath(Navigation.Uri).StartsWith("search/results"))
            return;

        // reset so the page shows loading again for the new dates
        _rooms = null;
        _errorMessage = null;

        // new dates mean new prices, so the old selection is not valid anymore
        _selection.Clear();

        // same validator as the search form, so the rules are written only once
        // Validate checks every rule on Stay and returns a result
        // validation.IsValid is true when all rules pass, false when at least one fails
        var validation = new SearchRequest.StayPeriod.Validator().Validate(Stay);

        // back to the search page when a rule fails, eg no dates or check out before check in
        // like a bouncer at the door, no valid dates means back to the search form
        if (!validation.IsValid)
        {
            Navigation.NavigateTo("/search");

            // stop here, no need to call the api with bad dates
            return;
        }

        // back from the guest form or the overview for the same dates, show the rooms picked before
        if (await LoadRoomsAsync())
            RestoreSelectionFromDraft();
    }

    // asks the api for the free rooms of the stay, in the language of the guest, false when the call failed
    private async Task<bool> LoadRoomsAsync()
    {
        var result = await RoomService.GetAvailableAsync(Stay);

        // the call failed, show a msg and an empty list instead of crashing
        if (!result.IsSuccess)
        {
            // eg the stay is longer than the max booking length, the server says why
            _errorMessage = result.Status == ResultStatus.Invalid
                ? result.ValidationErrors.Select(x => x.ErrorMessage).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))
                  ?? "Sorry, we could not load the rooms. Please try again later."
                : "Sorry, we could not load the rooms. Please try again later.";
            _rooms = [];
            _alternativePeriods = [];
            return false;
        }

        // all good, keep the rooms so the page can show them
        _rooms = result.Value.Rooms.ToList();
        _alternativePeriods = result.Value.AlternativePeriods?.ToList() ?? [];
        _totalCapacity = result.Value.TotalCapacity > 0 ? result.Value.TotalCapacity : null;
        _totalRooms = result.Value.TotalRooms > 0 ? result.Value.TotalRooms : null;
        return true;
    }

    // the room and rate texts come from the api in the language of the guest, so a new language needs a new call
    // * the selection is kept, the room types and rates stay the same in every language
    private void HandleLanguageChanged(object? sender, EventArgs e)
        => _ = InvokeAsync(async () =>
        {
            if (_rooms is null)
                return;

            await LoadRoomsAsync();
            StateHasChanged();
        });

    /// <summary>
    /// stops listening to the language changes when the guest leaves the page
    /// </summary>
    public void Dispose() => TextProvider.LanguageChanged -= HandleLanguageChanged;

    // puts the rooms of the draft back in the selection, only when the dates are the same
    // and only the rooms the api still sends as free, a room booked meanwhile is dropped
    // a rate that needs a longer stay is dropped too, eg its min nb of nights was raised meanwhile
    private void RestoreSelectionFromDraft()
    {
        if (Draft.CheckIn != CheckIn || Draft.CheckOut != CheckOut)
            return;

        foreach (var picked in Draft.Rooms)
        {
            // the draft keeps the physical rooms, the page shows their type
            var type = _rooms!.FirstOrDefault(t => t.RoomIds.Contains(picked.RoomId));
            if (type is null || !type.Rates.Any(x => x.Id == picked.RateId && MinStayText.IsBookable(x, Stay.Nights)))
                continue;

            var count = _selection.TryGetValue(type.RoomTypeId, out var current) ? current.Count + 1 : 1;
            _selection[type.RoomTypeId] = new TypeSelection(picked.RateId, count);
        }
    }

    // one-click selection of the recommended combination
    private void ApplyRecommendation()
    {
        if (Recommendation is null)
            return;

        _selection.Clear();
        foreach (var (roomTypeId, selection) in SelectionOf(Recommendation))
            _selection[roomTypeId] = selection;
    }

    // called by the continue btn of the summary, stores the stay and the picked rooms then goes to the extras
    // ! the booking needs physical rooms, so each type gives its first free rooms
    private void Continue()
    {
        // the summary disables the btn too, this guard keeps a too small selection out of the draft
        if (_rooms is null || _selection.Count == 0 || SelectedCapacity < Stay.Adults)
            return;

        var rooms = _selection.SelectMany(s =>
        {
            var type = _rooms.First(t => t.RoomTypeId == s.Key);
            var rate = type.Rates.First(x => x.Id == s.Value.RateId);
            return type.RoomIds.Take(s.Value.Count).Select(roomId =>
                new DraftRoom(roomId, type.Name, rate.Id, rate.Name, rate.Description, rate.PricePerNight, rate.TotalPrice, CancellationPolicyText.Of(rate), rate.TotalPriceExclVat,
                    rate.IncludedServices.Select(x => x.Id).ToList()));
        });

        Draft.SetRooms(CheckIn!.Value, CheckOut!.Value, Stay.Adults, rooms);
        Navigation.NavigateTo("/booking/extras");
    }

    // called by a card when the guest picks a rate, adds one room of the type or changes the rate of its rooms
    private void SelectRate(int roomTypeId, int rateId)
    {
        var count = _selection.TryGetValue(roomTypeId, out var current) ? current.Count : 1;
        _selection[roomTypeId] = new TypeSelection(rateId, count);
    }

    // called by the + and - of a card, 0 rooms takes the type out of the selection
    private void ChangeCount(RoomDto.Available type, int count)
    {
        if (!_selection.TryGetValue(type.RoomTypeId, out var current))
            return;

        if (count <= 0)
            _selection.Remove(type.RoomTypeId);
        else
            // never more rooms than the type has free
            _selection[type.RoomTypeId] = current with { Count = Math.Min(count, type.RoomIds.Count) };
    }

    // called by a card when the guest clicks remove
    private void RemoveRoomType(int roomTypeId)
    {
        _selection.Remove(roomTypeId);
    }

    // nb of guests the picked rooms fit together, eg 2 double rooms = 4, compared with the adults of the search
    private int SelectedCapacity => _rooms is null ? 0 :
        _selection.Sum(s => _rooms.First(t => t.RoomTypeId == s.Key).MaxGuests * s.Value.Count);

    // lines of the summary, one per picked room, built from the selection and the room types of the api
    private IReadOnlyList<SelectedRoom> SelectedRooms => _rooms is null ? [] :
        _selection.SelectMany(s =>
        {
            // the type and the rate behind the ids of the selection
            var type = _rooms.First(t => t.RoomTypeId == s.Key);
            var rate = type.Rates.First(x => x.Id == s.Value.RateId);
            return Enumerable.Repeat(new SelectedRoom(type.Name, rate.Name, rate.TotalPrice, rate.TotalPriceExclVat), s.Value.Count);
        }).ToList();

    // url of the detail page, the first free room of the type shows the same texts as the others
    // keeps the dates, guests and rooms so its back btn returns to these results
    private string DetailsUrlOf(RoomDto.Available type) => $"rooms/{type.RoomIds[0]}?checkIn={CheckIn:yyyy-MM-dd}&checkOut={CheckOut:yyyy-MM-dd}&adults={Stay.Adults}&rooms={Stay.Rooms}";

    // navigates to the results page with the alternative stay period dates
    private void SelectAlternativePeriod(RoomResponse.AlternativeStayPeriodDto alternative)
    {
        Navigation.NavigateTo($"/search/results?checkIn={alternative.CheckIn:yyyy-MM-dd}&checkOut={alternative.CheckOut:yyyy-MM-dd}&adults={Stay.Adults}&rooms={Stay.Rooms}");
    }

    // rate chosen for a room type, null when the type is not in the selection
    // TryGetValue gives true and the value when the key is there, false otherwise
    private int? SelectedRateOf(int roomTypeId) => _selection.TryGetValue(roomTypeId, out var selection) ? selection.RateId : null;

    // nb of rooms picked for a room type, 0 when the type is not in the selection
    private int SelectedCountOf(int roomTypeId) => _selection.TryGetValue(roomTypeId, out var selection) ? selection.Count : 0;
}

