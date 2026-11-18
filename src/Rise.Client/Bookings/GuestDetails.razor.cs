using Ardalis.Result;
using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Bookings;

namespace Rise.Client.Bookings;

/// <summary>
/// the guest opens their booking from the link in the confirmation, eg /booking/details/0123456789abcdef0123456789abcdef,
/// the token in the link opens it directly
/// without the link, on /booking/details, the guest types the booking number and the email address they booked with
/// </summary>
public partial class GuestDetails : LocalizedComponentBase
{
    /// <summary>
    /// the access token from the link, null on /booking/details
    /// </summary>
    [Parameter] public string? Token { get; set; }

    [Inject] public required IBookingService BookingService { get; set; }

    private readonly BookingRequest.GuestDetail _form = new();

    // null until the link or the search found the booking
    private BookingDto.GuestDetail? _booking;

    private bool _isLoading;

    private bool _isLoadingLink;

    // the token in the link matched no booking, eg copied wrong, then the guest can search instead
    private bool _isLinkNotFound;

    // the search form shows without a link or when the link found nothing
    private bool ShowSearch => Token is null || _isLinkNotFound;

    // why the booking could not be shown, eg a wrong email address
    private string? _errorMessage;

    private int Nights => _booking is null ? 0 : _booking.CheckOut.DayNumber - _booking.CheckIn.DayNumber;

    private decimal Total => (_booking?.Rooms.Sum(x => x.Total) ?? 0) + (_booking?.Extras.Sum(x => x.Total) ?? 0);

    // the server only sends a VAT-exclusive amount when VAT applied at booking time, so then the prices include VAT
    private bool IncludesVat => _booking?.Rooms.Any(x => x.TotalExclVat is not null) == true;

    protected override Task OnInitializedAsync() => LoadTextAsync();

    protected override async Task OnParametersSetAsync()
    {
        if (Token is null)
            return;

        _isLoadingLink = true;
        var result = await BookingService.GetGuestDetailByTokenAsync(new BookingRequest.GuestDetailByToken { Token = Token });
        _isLoadingLink = false;

        _booking = result.IsSuccess ? result.Value : null;
        // a token that is too short is Invalid, the same for the guest as an unknown one
        _isLinkNotFound = result.Status is ResultStatus.NotFound or ResultStatus.Invalid;
        _errorMessage = result.IsSuccess || _isLinkNotFound ? null : Text["BookingLoadError"];
    }

    private async Task FindBookingAsync()
    {
        _isLoading = true;
        _errorMessage = null;

        var result = await BookingService.GetGuestDetailAsync(_form);

        _isLoading = false;
        if (result.IsSuccess)
        {
            _booking = result.Value;
            return;
        }

        _booking = null;
        // a wrong email address is a NotFound too, so nobody learns which booking numbers exist
        _errorMessage = result.Status is ResultStatus.NotFound or ResultStatus.Invalid
            ? Text["BookingNotFound"]
            : Text["BookingLoadError"];
    }
}
