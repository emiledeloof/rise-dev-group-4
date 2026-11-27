using Microsoft.AspNetCore.Components;
using Rise.Shared.Bookings;
using Rise.Shared.Guests;

namespace Rise.Client.Pages;

/// <summary>
/// admin page with the previous and current guests and their contact details
/// </summary>
public partial class GuestList
{
    private const int PageSize = 10;

    private IReadOnlyList<GuestDto.Index>? _guests;
    private string? _errorMessage;
    private int _currentPage = 1;
    private int _totalCount;

    // what is typed in the box, only used once the admin submits the search
    private string _searchInput = string.Empty;

    // the search the list shows, the title and the empty msg use it
    private string _searchTerm = string.Empty;

    // an older answer must not replace a newer one when the admin searches twice quickly
    private int _loadVersion;

    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    // the latest booking can still be ahead or going on, then it is no last stay yet
    private static string StayLabel(GuestDto.Index guest)
    {
        if (guest.LastCheckIn > Today)
            return "Upcoming stay";

        return guest.LastCheckOut > Today ? "Current stay" : "Last stay";
    }

    private int TotalPages => _totalCount == 0 ? 1 : (int)Math.Ceiling(_totalCount / (double)PageSize);

    [Inject] public required IGuestService GuestService { get; set; }

    [Inject] public required IBookingService BookingService { get; set; }

    // the guest of the open history popup, null when it is closed
    private GuestDto.Index? _selectedGuest;

    // all bookings of that guest, also upcoming and cancelled ones, null while loading
    private IReadOnlyList<BookingDto.Index>? _history;
    private string? _historyError;

    private async Task OpenHistoryAsync(GuestDto.Index guest)
    {
        _selectedGuest = guest;
        _history = null;
        _historyError = null;

        // ponytail: no paging in the popup, 100 bookings is more than one guest makes
        var result = await BookingService.GetIndexAsync(new BookingRequest.Index
        {
            GuestId = guest.Id,
            Skip = 0,
            Take = 100,
            OrderBy = "CheckIn",
            OrderDescending = true,
        });

        // the admin closed the popup or opened another guest while this one was loading
        if (_selectedGuest != guest)
            return;

        if (!result.IsSuccess)
        {
            _historyError = "The bookings could not be loaded.";
            _history = [];
            return;
        }

        _history = [.. result.Value.Bookings];
    }

    private void CloseHistory() => _selectedGuest = null;

    protected override async Task OnInitializedAsync()
        => await LoadPageAsync();

    private async Task LoadPageAsync()
    {
        _guests = null; // show loading state
        _errorMessage = null;
        var version = ++_loadVersion;

        var result = await GuestService.GetIndexAsync(new GuestRequest.Index
        {
            SearchTerm = _searchTerm,
            Skip = (_currentPage - 1) * PageSize,
            Take = PageSize,
        });

        if (version != _loadVersion)
            return;

        if (!result.IsSuccess)
        {
            _errorMessage = "The guests could not be loaded.";
            _guests = [];
            return;
        }

        _guests = result.Value.Guests;
        _totalCount = result.Value.TotalCount;
    }

    // a new search starts again on the first page
    private async Task SearchAsync()
    {
        _searchTerm = _searchInput.Trim();
        _currentPage = 1;
        await LoadPageAsync();
    }

    private async Task GoToPageAsync(int page)
    {
        if (page < 1 || page > TotalPages || page == _currentPage)
            return;

        _currentPage = page;
        await LoadPageAsync();
    }
}
