using Ardalis.Result;
using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Bookings;
using Rise.Shared.Reviews;

namespace Rise.Client.Reviews;

/// <summary>
/// the guest reviews their stay on the booking page, the server decides when (<see cref="BookingDto.GuestDetail.CanReview"/>):
/// from the check-out day, once the stay is fully paid, one review per booking, no editing afterwards
/// the review stays hidden on the website until an admin publishes it
/// </summary>
public partial class GuestReview : LocalizedComponentBase
{
    /// <summary>
    /// the booking the guest opened
    /// </summary>
    [Parameter, EditorRequired] public required BookingDto.GuestDetail Booking { get; set; }

    /// <summary>
    /// the token of the link and the email the guest typed, the server checks them again like for the booking
    /// </summary>
    [Parameter, EditorRequired] public required string Token { get; set; }

    [Parameter, EditorRequired] public required string Email { get; set; }

    [Inject] public required IReviewService ReviewService { get; set; }

    private ReviewRequest.GuestCreate _form = new();

    // the booking the form was made for, a new booking (eg after a cancel) starts a new form
    private BookingDto.GuestDetail? _formBooking;

    // the review just sent, the booking still has none until it is loaded again
    private ReviewDto.Guest? _sent;

    private bool _isSending;

    private string? _errorMessage;

    // while typing, the form only gets the text on change, so the counter keeps its own count
    private int _textLength;

    private ReviewDto.Guest? ShownReview => _sent ?? Booking.Review;

    // the review form opens on the check-out day, before it a short note says so, never for a cancelled stay
    private bool IsStayToCome => Booking.Status != BookingStatus.Cancelled && Booking.Today < Booking.CheckOut;

    protected override Task OnInitializedAsync() => LoadTextAsync();

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_formBooking, Booking))
        {
            // the guest typed, keep the text, only the proof can change
            _form.Token = Token;
            _form.Email = Email;
            return;
        }

        _formBooking = Booking;
        _sent = null;
        _errorMessage = null;
        _form = new ReviewRequest.GuestCreate { Token = Token, Email = Email };
        _textLength = 0;
    }

    private void CountCharacters(ChangeEventArgs e) => _textLength = (e.Value as string)?.Length ?? 0;

    private async Task SendAsync()
    {
        _isSending = true;
        _errorMessage = null;

        Result<ReviewDto.Guest> result;
        try
        {
            result = await ReviewService.CreateGuestReviewAsync(_form);
        }
        finally
        {
            // ! also when the call throws, eg a cancelled request, or the btn keeps spinning
            _isSending = false;
        }

        if (result.IsSuccess)
        {
            _sent = result.Value;
            return;
        }

        _errorMessage = result.Status switch
        {
            // already reviewed, eg in an other tab, or the stay can't be reviewed anymore
            ResultStatus.Conflict => Text["ReviewNotPossible"],
            ResultStatus.NotFound => Text["BookingNotFound"],
            _ => Text["ReviewError"],
        };
    }
}
