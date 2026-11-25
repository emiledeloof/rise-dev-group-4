using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Rise.Client.Common;
using Rise.Client.I18nText;
using Rise.Shared.Bookings;
using Rise.Shared.PromotionCodes;

namespace Rise.Client.Bookings;

/// <summary>
/// overview of the whole booking, the last step before paying
/// shows what is in the <see cref="BookingDraft"/>, the booking is only saved when the guest clicks "Pay now"
/// </summary>
public partial class Overview : LocalizedComponentBase
{
    // booking the guest put together on the previous pages
    [Inject] public required BookingDraft Draft { get; set; }

    // client BookingService registered in Program.cs, calls the booking endpoint
    [Inject] public required IBookingService BookingService { get; set; }

    [Inject] public required IPromotionCodeService PromotionCodeService { get; set; }

    [Inject] public required NavigationManager Navigation { get; set; }

    // true while the booking is being saved, shows the spinner and blocks a 2nd click
    private bool _isPaying;

    // msg when a room was booked by someone else meanwhile, null when all is fine
    private string? _conflictMessage;

    // other errors sent back by the api
    private List<string> _errors = [];

    // id of the booking once it is saved, set when only the checkout failed so a retry doesn't save it twice
    private int? _createdBookingId;

    private string _promoCodeInput = string.Empty;
    private bool _isValidatingPromo;
    private string? _promoError;

    // results page with the dates of the draft, the picked rooms are shown again there
    private string RoomsUrl =>
        $"/search/results?checkIn={Draft.CheckIn:yyyy-MM-dd}&checkOut={Draft.CheckOut:yyyy-MM-dd}&adults={Draft.Adults}";

    private string SubmitButtonLabel => !Draft.IsManualBooking || Draft.PaymentOption == BookingPaymentOptions.Stripe
        ? Text["PayNow"]
        : "Create booking";

    private void SelectPaymentOption(string paymentOption)
    {
        Draft.SetPaymentOption(paymentOption);
    }

    /// <summary>
    /// a missing step sends the guest back to it, eg after a page refresh the draft is empty
    /// </summary>
    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();

        if (!Draft.HasRooms)
            Navigation.NavigateTo("/search");
        else if (!Draft.IsSimulation && Draft.Guest is null)
            Navigation.NavigateTo("/guests/create");
    }

    // saves the booking, then opens the Stripe checkout page
    private async Task PayAsync()
    {
        if (_isPaying || Draft.IsSimulation)
            return;

        _isPaying = true;
        _conflictMessage = null;
        _errors = [];

        try
        {
            // a retry after a failed checkout reuses the saved booking, saving it again would conflict with itself
            if (_createdBookingId is null)
            {
                var result = await BookingService.CreateAsync(Draft.ToCreateRequest());

                if (!result.IsSuccess)
                {
                    if (result.Status == ResultStatus.Conflict)
                    {
                        _conflictMessage = result.Errors.FirstOrDefault()
                            ?? "One of the rooms is no longer available for these dates.";
                        return;
                    }

                    _errors = ToErrors(result, "Sorry, we could not save your booking. Please try again later.");
                    return;
                }

                _createdBookingId = result.Value.BookingId;
            }

            if (Draft.IsManualBooking && Draft.PaymentOption != BookingPaymentOptions.Stripe)
            {
                var bookingId = _createdBookingId.Value;
                Draft.Clear();
                Navigation.NavigateTo($"/admin/bookings/{bookingId}");
                return;
            }

            var checkout = await BookingService.CreateCheckoutSessionAsync(
                new BookingRequest.CreateCheckoutSession { BookingId = _createdBookingId.Value });

            if (!checkout.IsSuccess)
            {
                _errors = ToErrors(checkout, "Your booking is saved but we could not start the payment. Please try again.");
                return;
            }

            // Stripe is another site, forceLoad leaves the app, Stripe sends the guest back to the confirmation page
            Draft.Clear();
            Navigation.NavigateTo(checkout.Value.CheckoutUrl, forceLoad: true);
        }
        finally
        {
            _isPaying = false;
        }
    }

    // validation errors and other errors of the api, the fallback when it sent none
    private static List<string> ToErrors(IResult result, string fallback)
    {
        var errors = result.ValidationErrors.Select(e => e.ErrorMessage)
            .Concat(result.Errors)
            .ToList();

        if (errors.Count == 0)
            errors.Add(fallback);

        return errors;
    }

    private void StartNewSimulation()
    {
        Draft.StartSimulation();
        Navigation.NavigateTo("/search");
    }

    private void EndSimulation()
    {
        Draft.EndSimulation();
        Navigation.NavigateTo("/admin/booking-list");
    }

    private async Task ApplyPromotionCodeAsync()
    {
        if (string.IsNullOrWhiteSpace(_promoCodeInput) || _isValidatingPromo)
            return;

        _isValidatingPromo = true;
        _promoError = null;

        try
        {
            var request = new PromotionCodeRequest.Validate
            {
                Code = _promoCodeInput.Trim(),
                GuestEmail = Draft.Guest?.Email,
                CheckIn = Draft.CheckIn ?? DateOnly.FromDateTime(DateTime.Today),
                CheckOut = Draft.CheckOut ?? DateOnly.FromDateTime(DateTime.Today.AddDays(1)),
                Rooms = Draft.Rooms.Select(r => new PromotionCodeRequest.Validate.RoomSelection
                {
                    RoomId = r.RoomId,
                    RateId = r.RateId,
                }).ToList(),
            };

            var result = await PromotionCodeService.ValidateAsync(request);
            if (result.IsSuccess)
            {
                Draft.ApplyPromotion(result.Value.Code, result.Value.DiscountAmount);
                _promoCodeInput = string.Empty;
                _promoError = null;
            }
            else
            {
                _promoError = result.Errors.FirstOrDefault()
                    ?? result.ValidationErrors.FirstOrDefault()?.ErrorMessage
                    ?? Text["PromotionCodeInvalid"];
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to validate promotion code {Code}", _promoCodeInput);
            _promoError = Text["PromotionCodeValidationError"];
        }
        finally
        {
            _isValidatingPromo = false;
        }
    }

    private void RemovePromotionCode()
    {
        Draft.RemovePromotion();
        _promoError = null;
    }

    private async Task HandlePromoKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Enter")
        {
            await ApplyPromotionCodeAsync();
        }
    }
}
