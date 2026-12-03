using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Bookings;
using Rise.Shared.Common;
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

    private static readonly DateOnly Today = EstateClock.Today();

    // the search the list shows, not what is still being typed
    private string PrintUrl => $"/api/guests/pdf?searchTerm={Uri.EscapeDataString(_searchTerm)}";

    // the search the list shows, not what is still being typed
    private string ExcelUrl => $"/api/guests/excel?searchTerm={Uri.EscapeDataString(_searchTerm)}";

    private int TotalPages => _totalCount == 0 ? 1 : (int)Math.Ceiling(_totalCount / (double)PageSize);

    // the name an erased guest gets, Rise.Domain is out of reach of the client
    private const string DeletedGuestName = "Deleted guest";

    // the guest of the confirmation popup, null while it is closed
    private GuestDto.Index? _guestToErase;
    private string? _eraseError;
    private bool _isErasing;

    // a stay now or later blocks the erasure, the server refuses it too
    private static bool HasStayToCome(GuestDto.Index guest) => guest.LastCheckOut > Today;

    private void AskErase(GuestDto.Index guest)
    {
        _guestToErase = guest;
        _eraseError = null;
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
            _eraseError = result.FirstError("The personal data could not be deleted.");
            return;
        }

        _guestToErase = null;
        Toasts.Success($"The personal data of {guest.Name} is deleted.");
        await LoadPageAsync();
    }

    // ToggleSwitch blocks double clicks while this runs and goes back when CanPayOnSite stays the same
    private async Task SetOnSitePaymentAsync(GuestDto.Index guest, bool canPayOnSite)
    {
        var result = await GuestService.SetOnSitePaymentAsync(new GuestRequest.SetOnSitePayment
        {
            GuestId = guest.Id,
            CanPayOnSite = canPayOnSite,
        });

        var success = canPayOnSite
            ? $"{guest.Name} can pay on site."
            : $"{guest.Name} can no longer pay on site.";

        if (Toasts.FromResult(result, success, $"Pay on site could not be changed for {guest.Name}."))
            guest.CanPayOnSite = canPayOnSite;
    }

    [Inject] public required IGuestService GuestService { get; set; }

    /// <summary>
    /// feedback after the personal data of a guest was deleted or pay on site was changed
    /// </summary>
    [Inject] public required ToastService Toasts { get; set; }

    [Inject] public required IBookingAdminService BookingAdminService { get; set; }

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
        var result = await BookingAdminService.GetIndexAsync(new BookingRequest.Index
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
