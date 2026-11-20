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
public partial class Results : LocalizedComponentBase
{
    private static CultureInfo DateDisplayCulture =>
        OperatingSystem.IsBrowser() ? CultureInfo.CurrentCulture : CultureInfo.InvariantCulture;

    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();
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

    // free rooms from the api, null while the page is still loading
    private IReadOnlyList<RoomDto.Available>? _rooms;
    private IReadOnlyList<RoomResponse.AlternativeStayPeriodDto> _alternativePeriods = [];
    private int? _totalCapacity;
    private int? _totalRooms;

    // msg shown when the api call fails, null when all is fine
    private string? _errorMessage;

    // rooms the guest picked, key = id of the room, value = id of the chosen rate
    // one selected rate per room; the room can still offer multiple rates to choose from
    private readonly Dictionary<int, int> _selection = [];

    // computed Booking.com style recommendation based on available rooms and search criteria
    private RecommendedCombination? Recommendation =>
        RecommendedCombination.FindBest(_rooms, Stay.Adults, Stay.Rooms);

    // true when the current selection matches the recommended combination
    private bool IsRecommendationSelected =>
        Recommendation is not null &&
        Recommendation.Items.Count == _selection.Count &&
        Recommendation.Items.All(item => _selection.TryGetValue(item.Room.Id, out var rateId) && rateId == item.Rate.Id);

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

        // ask the api for the free rooms of the stay
        var result = await RoomService.GetAvailableAsync(Stay);

        // the call failed, show a msg and an empty list instead of crashing
        if (!result.IsSuccess)
        {
            _errorMessage = "Sorry, we could not load the rooms. Please try again later.";
            _rooms = [];
            _alternativePeriods = [];
            return;
        }

        // all good, keep the rooms so the page can show them
        _rooms = result.Value.Rooms.ToList();
        _alternativePeriods = result.Value.AlternativePeriods?.ToList() ?? [];
        _totalCapacity = result.Value.TotalCapacity > 0 ? result.Value.TotalCapacity : null;
        _totalRooms = result.Value.TotalRooms > 0 ? result.Value.TotalRooms : null;

        // back from the guest form or the overview for the same dates, show the rooms picked before
        RestoreSelectionFromDraft();
    }

    // puts the rooms of the draft back in the selection, only when the dates are the same
    // and only the room and rate pairs the api still sends, a room booked meanwhile is dropped
    // a rate that needs a longer stay is dropped too, eg its min nb of nights was raised meanwhile
    private void RestoreSelectionFromDraft()
    {
        if (Draft.CheckIn != CheckIn || Draft.CheckOut != CheckOut)
            return;

        foreach (var picked in Draft.Rooms)
        {
            var room = _rooms!.FirstOrDefault(r => r.Id == picked.RoomId);
            if (room is not null && room.Rates.Any(x => x.Id == picked.RateId && MinStayText.IsBookable(x, Stay.Nights)))
                _selection[picked.RoomId] = picked.RateId;
        }
    }

    // one-click selection of the recommended combination
    private void ApplyRecommendation()
    {
        if (Recommendation is null)
            return;

        _selection.Clear();
        foreach (var item in Recommendation.Items)
        {
            _selection[item.Room.Id] = item.Rate.Id;
        }
    }

    // called by the continue btn of the summary, stores the stay and the picked rooms then goes to the extras
    private void Continue()
    {
        if (_rooms is null || _selection.Count == 0)
            return;

        var rooms = _selection.Select(s =>
        {
            var room = _rooms.First(r => r.Id == s.Key);
            var rate = room.Rates.First(x => x.Id == s.Value);
            return new DraftRoom(room.Id, room.Name, rate.Id, rate.Name, rate.Description, rate.PricePerNight, rate.TotalPrice, CancellationPolicyText.Of(rate), rate.TotalPriceExclVat,
                rate.IncludedServices.Select(x => x.Id).ToList());
        });

        Draft.SetRooms(CheckIn!.Value, CheckOut!.Value, Stay.Adults, rooms);
        Navigation.NavigateTo("/booking/extras");
    }

    // called by a card when the guest picks a rate, adds the room or changes its rate
    private void SelectRate(int roomId, int rateId)
    {
        _selection[roomId] = rateId;
    }

    // called by a card when the guest clicks remove
    private void RemoveRoom(int roomId)
    {
        _selection.Remove(roomId);
    }

    // lines of the summary, built from the selection and the rooms of the api
    private IReadOnlyList<SelectedRoom> SelectedRooms => _rooms is null ? [] :
        _selection.Select(s =>
        {
            // the room and the rate behind the 2 ids of the selection
            var room = _rooms.First(r => r.Id == s.Key);
            var rate = room.Rates.First(x => x.Id == s.Value);
            return new SelectedRoom(room.Name, rate.Name, rate.TotalPrice, rate.TotalPriceExclVat);
        }).ToList();

    // url of the detail page of a room, keeps the dates, guests and rooms so its back btn returns to these results
    private string DetailsUrlOf(int roomId) => $"rooms/{roomId}?checkIn={CheckIn:yyyy-MM-dd}&checkOut={CheckOut:yyyy-MM-dd}&adults={Stay.Adults}&rooms={Stay.Rooms}";

    // navigates to the results page with the alternative stay period dates
    private void SelectAlternativePeriod(RoomResponse.AlternativeStayPeriodDto alternative)
    {
        Navigation.NavigateTo($"/search/results?checkIn={alternative.CheckIn:yyyy-MM-dd}&checkOut={alternative.CheckOut:yyyy-MM-dd}&adults={Stay.Adults}&rooms={Stay.Rooms}");
    }

    // rate chosen for a room, null when the room is not in the selection
    // TryGetValue gives true and the value when the key is there, false otherwise
    private int? SelectedRateOf(int roomId) => _selection.TryGetValue(roomId, out var rateId) ? rateId : null;
}

