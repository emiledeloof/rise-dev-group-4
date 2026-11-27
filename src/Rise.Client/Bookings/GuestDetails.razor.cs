using Ardalis.Result;
using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Bookings;

namespace Rise.Client.Bookings;

/// <summary>
/// the guest opens their booking from the link in the confirmation, eg /booking/details/0123456789abcdef0123456789abcdef,
/// and types the email address they booked with, the booking only shows when both match
/// without a valid link the page explains where to find it
/// </summary>
public partial class GuestDetails : LocalizedComponentBase
{
    /// <summary>
    /// the access token from the link, null on /booking/details
    /// </summary>
    [Parameter] public string? Token { get; set; }

    [Inject] public required IBookingService BookingService { get; set; }

    private readonly BookingRequest.GuestDetail _form = new();

    // null until the guest entered the right email address, then the form makes room for the booking
    private BookingDto.GuestDetail? _booking;

    private bool _isLoading;

    // why the booking could not be shown, eg a wrong email address
    private string? _errorMessage;

    // a token is always 32 hex chars, a cut off link can never match, so it gets the error box and not the form
    private bool HasValidLink => Token is { Length: 32 } && Token.All(char.IsAsciiHexDigit);

    private int Nights => _booking is null ? 0 : _booking.CheckOut.DayNumber - _booking.CheckIn.DayNumber;

    private decimal Total => (_booking?.Rooms.Sum(x => x.Total) ?? 0) + (_booking?.Extras.Sum(x => x.Total) ?? 0);

    // the prices include VAT when VAT applied at booking time
    private bool IncludesVat => _booking?.Rooms.Any(x => x.IncludesVat) == true;

    // ── cancel ──────────────────────────────────────────────────────────────

    // booking room ids the guest ticked
    private readonly HashSet<int> _selected = [];

    // between the first click and the yes: the guest sees what will be cancelled and can still go back
    private bool _confirming;

    private bool _isCancelling;

    // new nb of guests, only asked when the rooms the guest keeps are too small for everybody
    private int _adults;

    // shown above the booking after a successful cancellation
    private bool _cancelConfirmed;

    private string? _cancelError;

    // ! the server decides which rooms can still be cancelled (day before check-in, estate time), the page only shows them
    private List<BookingDto.GuestRoomDto> CancellableRooms =>
        _booking?.Rooms.Where(x => _booking.CancellableRoomIds.Contains(x.Id)).ToList() ?? [];

    private DateOnly LastCancelDay => _booking?.CheckIn.AddDays(-1) ?? default;

    private int RemainingCapacity => _booking?.Rooms.Where(x => !_selected.Contains(x.Id)).Sum(x => x.MaxGuests) ?? 0;

    // when every room goes nobody has to fit anywhere
    private bool KeepsRooms => _booking is not null && _booking.Rooms.Any(x => !_selected.Contains(x.Id));

    private bool GuestsNoLongerFit => KeepsRooms && RemainingCapacity < _booking!.Adults;

    // at most what was booked and what the remaining rooms sleep, the server checks both again
    private int MaxGuestsStaying => Math.Min(_booking?.Adults ?? 0, RemainingCapacity);

    private bool CanAskConfirmation => _selected.Count > 0 && (!GuestsNoLongerFit || _adults is >= 1 && _adults <= MaxGuestsStaying);

    private string SelectedRoomNames => string.Join(", ", CancellableRooms.Where(x => _selected.Contains(x.Id)).Select(x => x.RoomName));

    // ── refund ──────────────────────────────────────────────────────────────

    // what the policies of the selected rooms give back today
    private decimal PolicyRefund => CancellableRooms.Where(x => _selected.Contains(x.Id)).Sum(x => x.RefundAmount);

    // ! an estimate: the policy of today, capped by what was paid, the real refund is only decided after the cancellation
    private decimal Refund => Math.Min(PolicyRefund, _booking?.RefundableAmount ?? 0m);

    private bool IsRefundCapped => Refund < PolicyRefund;

    // with the date, the refund can be lower after midnight
    private string RefundLabel => string.Format(Text["RefundIfCancelToday"], Format.Date(_booking?.Today ?? default));

    // the refund step of today: the 1st deadline that hasn't passed, null is the last step, no refund
    private bool IsCurrent(BookingDto.GuestRoomDto room, BookingDto.RefundDeadlineDto? deadline)
        => room.RefundDeadlines.FirstOrDefault(x => x.Until >= _booking!.Today) == deadline;

    protected override Task OnInitializedAsync() => LoadTextAsync();

    protected override void OnParametersSet() => _form.Token = Token ?? string.Empty;

    private async Task FindBookingAsync()
    {
        _isLoading = true;
        _errorMessage = null;

        var result = await BookingService.GetGuestDetailAsync(_form);

        _isLoading = false;
        if (result.IsSuccess)
        {
            ShowBooking(result.Value);
            return;
        }

        // a wrong email address is a NotFound too, so nobody learns which links are real
        _errorMessage = result.Status is ResultStatus.NotFound or ResultStatus.Invalid
            ? Text["BookingNotFound"]
            : Text["BookingLoadError"];
    }

    private void ShowBooking(BookingDto.GuestDetail booking)
    {
        _booking = booking;
        _selected.Clear();
        _confirming = false;
        _adults = booking.Adults;

        // one room to cancel, nothing to choose
        if (booking.CancellableRoomIds.Count == 1)
            _selected.Add(booking.CancellableRoomIds[0]);
    }

    private void ToggleRoom(int bookingRoomId)
    {
        if (!_selected.Remove(bookingRoomId))
            _selected.Add(bookingRoomId);

        // the max may have changed, start again from the most that fit
        _adults = Math.Max(1, MaxGuestsStaying);
        _cancelError = null;
    }

    private void AskConfirmation()
    {
        _cancelError = null;
        _confirming = true;
    }

    private void KeepBooking() => _confirming = false;

    private async Task CancelAsync()
    {
        _isCancelling = true;
        _cancelError = null;

        // the same token and email that opened the booking, the server checks them again
        var result = await BookingService.GuestCancelAsync(new BookingRequest.GuestCancel
        {
            Token = _form.Token,
            Email = _form.Email,
            BookingRoomIds = [.. _selected],
            Adults = GuestsNoLongerFit ? _adults : null,
        });

        _isCancelling = false;
        if (result.IsSuccess)
        {
            ShowBooking(result.Value);
            _cancelConfirmed = true;
            return;
        }

        _confirming = false;
        _cancelError = result.Status switch
        {
            ResultStatus.Conflict => Text["CancelNoLongerPossible"],
            ResultStatus.Invalid => string.Format(Text["RemainingRoomsFit"], RemainingCapacity),
            ResultStatus.NotFound => Text["BookingNotFound"],
            _ => Text["CancelError"],
        };
    }
}
