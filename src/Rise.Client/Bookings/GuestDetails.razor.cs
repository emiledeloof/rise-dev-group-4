using Ardalis.Result;
using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Bookings;

namespace Rise.Client.Bookings;

/// <summary>
/// the guest opens their booking from the link in the confirmation, eg /booking/details/42,
/// or searches it on /booking/details with the booking number
/// the booking only shows after the guest entered the email address they booked with
/// </summary>
public partial class GuestDetails : LocalizedComponentBase
{
    /// <summary>
    /// null on /booking/details, then the guest types the booking number
    /// </summary>
    [Parameter] public int? BookingId { get; set; }

    [Inject] public required IBookingService BookingService { get; set; }

    private readonly BookingRequest.GuestDetail _form = new();

    // null until the guest entered the right email address
    private BookingDto.GuestDetail? _booking;

    private bool _isLoading;

    // why the booking could not be shown, eg a wrong email address
    private string? _errorMessage;

    private int Nights => _booking is null ? 0 : _booking.CheckOut.DayNumber - _booking.CheckIn.DayNumber;

    private decimal Total => (_booking?.Rooms.Sum(x => x.Total) ?? 0) + (_booking?.Extras.Sum(x => x.Total) ?? 0);

    // the server only sends a VAT-exclusive amount when VAT applied at booking time, so then the prices include VAT
    private bool IncludesVat => _booking?.Rooms.Any(x => x.TotalExclVat is not null) == true;

    protected override Task OnInitializedAsync() => LoadTextAsync();

    // set before the validator runs, it only asks for the booking number when there is no id
    protected override void OnParametersSet() => _form.BookingId = BookingId;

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
        // a wrong email address is a NotFound too, so nobody learns which booking ids exist
        _errorMessage = result.Status is ResultStatus.NotFound or ResultStatus.Invalid
            ? Text["BookingNotFound"]
            : Text["BookingLoadError"];
    }
}
