using Ardalis.Result;
using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Bookings;

namespace Rise.Client.Bookings;

/// <summary>
/// the guest opens their booking from the link in the confirmation, eg /booking/details/20261012-SVM-000042/0123456789abcdef0123456789abcdef,
/// and types the email address they booked with, the booking only shows when the signature and the email both match
/// without a valid link the page explains where to find it
/// </summary>
public partial class GuestDetails : LocalizedComponentBase
{
    /// <summary>
    /// from the link, null on /booking/details
    /// </summary>
    [Parameter] public string? BookingNumber { get; set; }

    /// <summary>
    /// from the link, the part the server signed, null when the link was cut off
    /// </summary>
    [Parameter] public string? Signature { get; set; }

    [Inject] public required IBookingService BookingService { get; set; }

    private readonly BookingRequest.GuestDetail _form = new();

    // null until the guest entered the right email address, then the form makes room for the booking
    private BookingDto.GuestDetail? _booking;

    private bool _isLoading;

    // why the booking could not be shown, eg a wrong email address
    private string? _errorMessage;

    // a signature is always 32 hex chars, a cut off link can never match, so it gets the error box and not the form
    private bool HasValidLink => !string.IsNullOrWhiteSpace(BookingNumber)
        && Signature is { Length: 32 } && Signature.All(char.IsAsciiHexDigit);

    private int Nights => _booking is null ? 0 : _booking.CheckOut.DayNumber - _booking.CheckIn.DayNumber;

    private decimal Total => (_booking?.Rooms.Sum(x => x.Total) ?? 0) + (_booking?.Extras.Sum(x => x.Total) ?? 0);

    // the server only sends a VAT-exclusive amount when VAT applied at booking time, so then the prices include VAT
    private bool IncludesVat => _booking?.Rooms.Any(x => x.TotalExclVat is not null) == true;

    protected override Task OnInitializedAsync() => LoadTextAsync();

    protected override void OnParametersSet()
    {
        _form.BookingNumber = BookingNumber ?? string.Empty;
        _form.Signature = Signature ?? string.Empty;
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

        // a wrong email address is a NotFound too, so nobody learns which links are real
        _errorMessage = result.Status is ResultStatus.NotFound or ResultStatus.Invalid
            ? Text["BookingNotFound"]
            : Text["BookingLoadError"];
    }
}
