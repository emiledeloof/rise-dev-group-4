using Microsoft.AspNetCore.Components;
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

    // the name an erased guest gets, Rise.Domain is out of reach of the client
    private const string DeletedGuestName = "Deleted guest";

    // the guest of the confirmation popup, null while it is closed
    private GuestDto.Index? _guestToErase;
    private string? _eraseError;
    private string? _erasedMessage;
    private bool _isErasing;

    // a stay now or later blocks the erasure, the server refuses it too
    private static bool HasStayToCome(GuestDto.Index guest) => guest.LastCheckOut > Today;

    private void AskErase(GuestDto.Index guest)
    {
        _guestToErase = guest;
        _eraseError = null;
        _erasedMessage = null;
    }

    private void CancelErase()
    {
        if (!_isErasing)
            _guestToErase = null;
    }

    private async Task EraseAsync()
    {
        if (_guestToErase is null || _isErasing)
            return;

        _isErasing = true;
        _eraseError = null;
        var guest = _guestToErase;

        var result = await GuestService.DeletePersonalDataAsync(guest.Id);
        _isErasing = false;

        if (!result.IsSuccess)
        {
            // the server says why, e.g. a stay booked since the list was loaded
            _eraseError = result.Errors.FirstOrDefault() ?? "The personal data could not be deleted.";
            return;
        }

        _guestToErase = null;
        _erasedMessage = $"The personal data of {guest.Name} is deleted.";
        await LoadPageAsync();
    }

    [Inject] public required IGuestService GuestService { get; set; }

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
