using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Rise.Client.Common;
using Rise.Client.I18nText;
using Rise.Shared.Bookings;
using Rise.Shared.Guests;
using Rise.Shared.Identity;
using Rise.Shared.PromotionCodes;
using Rise.Shared.RatePricing;

namespace Rise.Client.Bookings;

/// <summary>
/// overview of the whole booking, the last step before paying
/// shows what is in the <see cref="BookingDraft"/>, the booking is only saved when the guest clicks "Pay now"
/// </summary>
public partial class Overview : LocalizedComponentBase
{
    [CascadingParameter] private Task<AuthenticationState>? AuthStateTask { get; set; }

    // booking the guest put together on the previous pages
    [Inject] public required BookingDraft Draft { get; set; }

    // client BookingService registered in Program.cs, calls the booking endpoint
    [Inject] public required IBookingService BookingService { get; set; }

    [Inject] public required IPromotionCodeService PromotionCodeService { get; set; }

    [Inject] public required NavigationManager Navigation { get; set; }

    [Inject] public required ToastService Toasts { get; set; }

    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;

    // true when the current user is an authenticated administrator (can override calculated net prices)
    private bool _isAdmin;

    // room currently being edited for a custom net price, null when closed
    private int? _editingRoomId;

    // input value of the custom net price per night
    private decimal? _overrideNetPriceInput;

    // validation error for the price override form
    private string? _overrideError;

    // true while the booking is being saved, shows the spinner and blocks a 2nd click
    private bool _isPaying;

    // msg when a room was booked by someone else meanwhile, null when all is fine
    private string? _conflictMessage;

    // other errors sent back by the api
    private List<string> _errors = [];

    // id of the booking once it is saved, set when only the checkout failed so a retry doesn't save it twice
    private int? _createdBookingId;
    private string? _createdAccessToken;

    private string _promoCodeInput = string.Empty;
    private bool _isValidatingPromo;
    private string? _promoError;

    // previous step of the booking, a simulation goes from the extras straight to this page
    private string BackUrl => Draft.IsSimulation ? "/booking/extras" : "/guests/create";

    private string BackLabel => Draft.IsSimulation ? Text["BackToExtras"] : Text["BackToYourDetails"];

    private string SubmitButtonLabel => Draft.PaymentOption == BookingPaymentOptions.Stripe
        ? Text["PayNow"]
        : Draft.IsManualBooking ? "Create booking" : Text["ConfirmBooking"];

    // true when the admin allowed the email of the guest to pay on site, then the guest gets the switch
    private bool _canPayOnSite;

    private void SetPayOnSite(bool payOnSite)
        => Draft.SetPaymentOption(payOnSite ? BookingPaymentOptions.PayOnSite : BookingPaymentOptions.Stripe);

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
        {
            Navigation.NavigateTo("/search");
            return;
        }

        if (!Draft.IsSimulation && Draft.Guest is null)
        {
            Navigation.NavigateTo("/guests/create");
            return;
        }

        if (AuthStateTask is not null)
        {
            var authState = await AuthStateTask;
            _isAdmin = authState.User.IsInRole(AppRoles.Administrator);
        }

        if (!Draft.IsManualBooking && !Draft.IsSimulation && Draft.Guest is { } guest
            && ServiceProvider.GetService<IGuestService>() is { } guestService)
        {
            var eligibility = await guestService.GetOnSitePaymentEligibilityAsync(
                new GuestRequest.OnSitePaymentEligibility { Email = guest.Email });
            _canPayOnSite = eligibility.IsSuccess && eligibility.Value.IsEligible;
        }

        // ! the draft can keep pay on site from before the email changed, the server would refuse it anyway
        if (!Draft.IsManualBooking && !_canPayOnSite)
            Draft.SetPaymentOption(BookingPaymentOptions.Stripe);

        if (_isAdmin && ServiceProvider.GetService<IRatePricingService>() is { } ratePricingService)
        {
            var settingsResult = await ratePricingService.GetGeneralSettingsAsync();
            if (settingsResult.IsSuccess && settingsResult.Value is { } settings)
                Draft.SetVatSettings(settings.IsVatEnabled, settings.VatPercentage);
        }
    }

    private void OpenPriceOverride(DraftRoom room)
    {
        _overrideError = null;
        _editingRoomId = room.RoomId;
        _overrideNetPriceInput = Draft.GetNetPriceOverride(room.RoomId) ?? Draft.OriginalNetPricePerNightOf(room);
    }

    private void CancelPriceOverride()
    {
        _editingRoomId = null;
        _overrideError = null;
    }

    private async Task ApplyPriceOverrideAsync(int roomId)
    {
        if (_overrideNetPriceInput is null || _overrideNetPriceInput.Value <= 0m)
        {
            _overrideError = "The custom net price must be greater than zero.";
            return;
        }

        if (decimal.Round(_overrideNetPriceInput.Value, 2) != _overrideNetPriceInput.Value)
        {
            _overrideError = "The custom net price can have at most 2 decimal places.";
            return;
        }

        Draft.SetNetPriceOverride(roomId, _overrideNetPriceInput.Value);
        _editingRoomId = null;
        _overrideError = null;

        if (Draft.AppliedPromotionCode is { } activeCode)
            await ValidatePromotionCodeAsync(activeCode, clearInputOnSuccess: false);
    }

    private async Task ResetPriceOverrideAsync(int roomId)
    {
        Draft.SetNetPriceOverride(roomId, null);
        if (_editingRoomId == roomId)
            _editingRoomId = null;
        _overrideError = null;

        if (Draft.AppliedPromotionCode is { } activeCode)
            await ValidatePromotionCodeAsync(activeCode, clearInputOnSuccess: false);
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
                    if (result.Status == ResultStatus.Unavailable)
                    {
                        Toasts.Error(result.FirstError("Please try again later."));
                        return;
                    }

                    if (result.Status == ResultStatus.Conflict)
                    {
                        _conflictMessage = result.FirstError("One of the rooms is no longer available for these dates.");
                        return;
                    }

                    _errors = ToErrors(result, "Sorry, we could not save your booking. Please try again later.");
                    return;
                }

                _createdBookingId = result.Value.BookingId;
                _createdAccessToken = result.Value.AccessToken;
            }

            if (Draft.IsManualBooking && Draft.PaymentOption != BookingPaymentOptions.Stripe)
            {
                var bookingId = _createdBookingId.Value;
                Draft.Clear();
                Navigation.NavigateTo($"/admin/bookings/{bookingId}");
                return;
            }

            // the guest pays during the stay, no Stripe, same confirmation page with the link token
            // ! the email goes in the history state, not in the url, the page needs it to load the booking
            if (Draft.PaymentOption == BookingPaymentOptions.PayOnSite && _createdAccessToken is { } token)
            {
                var email = Draft.Guest!.Email;
                Draft.Clear();
                Navigation.NavigateTo($"/booking/confirmation?booking={token}", new NavigationOptions { HistoryEntryState = email });
                return;
            }

            var checkout = await BookingService.CreateCheckoutSessionAsync(
                new BookingRequest.CreateCheckoutSession { Token = _createdAccessToken ?? string.Empty, Email = Draft.Guest?.Email ?? string.Empty });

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

    private bool RemarksNearLimit => (Draft.Remarks?.Length ?? 0) > 450;

    private void OnRemarksInput(ChangeEventArgs e)
    {
        Draft.SetRemarks(e.Value?.ToString());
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

    private Task ApplyPromotionCodeAsync()
        => string.IsNullOrWhiteSpace(_promoCodeInput) || _isValidatingPromo
            ? Task.CompletedTask
            : ValidatePromotionCodeAsync(_promoCodeInput.Trim(), clearInputOnSuccess: true);

    private async Task ValidatePromotionCodeAsync(string code, bool clearInputOnSuccess)
    {
        if (string.IsNullOrWhiteSpace(code) || _isValidatingPromo)
            return;

        _isValidatingPromo = true;
        _promoError = null;

        try
        {
            var request = new PromotionCodeRequest.Validate
            {
                Code = code,
                GuestEmail = Draft.Guest?.Email,
                CheckIn = Draft.CheckIn ?? DateOnly.FromDateTime(DateTime.Today),
                CheckOut = Draft.CheckOut ?? DateOnly.FromDateTime(DateTime.Today.AddDays(1)),
                Rooms = Draft.Rooms.Select(r => new PromotionCodeRequest.Validate.RoomSelection
                {
                    RoomId = r.RoomId,
                    RateId = r.RateId,
                    CustomNetPricePerNight = Draft.GetNetPriceOverride(r.RoomId),
                }).ToList(),
            };

            var result = await PromotionCodeService.ValidateAsync(request);
            if (result.IsSuccess)
            {
                Draft.ApplyPromotion(result.Value.Code, result.Value.DiscountAmount);
                if (clearInputOnSuccess)
                    _promoCodeInput = string.Empty;
                _promoError = null;
            }
            else
            {
                if (!clearInputOnSuccess)
                    Draft.RemovePromotion();

                _promoError = result.FirstError(Text["PromotionCodeInvalid"]);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to validate promotion code {Code}", code);
            if (!clearInputOnSuccess)
                Draft.RemovePromotion();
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
