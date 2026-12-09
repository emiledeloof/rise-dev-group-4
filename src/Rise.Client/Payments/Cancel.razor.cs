using Microsoft.AspNetCore.Components;
using Rise.Client.Bookings;
using Rise.Client.Common;
using Rise.Shared.Bookings;

namespace Rise.Client.Payments;

/// <summary>
/// Page shown when a guest cancels or encounters a failure during Stripe checkout.
/// Clearly informs them of the failure, provides next steps to resolve it, and lets them retry payment.
/// </summary>
public partial class Cancel : LocalizedComponentBase
{
    [SupplyParameterFromQuery(Name = "session_id")]
    public string? SessionId { get; set; }

    [Inject]
    public required IBookingService BookingService { get; set; }

    [Inject]
    public required NavigationManager Navigation { get; set; }

    [Inject]
    public required BookingDraft Draft { get; set; }

    [Inject]
    public required ToastService Toasts { get; set; }

    private BookingDto.Detail? _booking;
    private bool _isRetrying;

    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();

        if (!string.IsNullOrWhiteSpace(SessionId))
        {
            var result = await BookingService.GetDetailByCheckoutSessionAsync(SessionId);
            if (result.IsSuccess)
            {
                _booking = result.Value;
            }
        }
    }

    private async Task RetryPaymentAsync()
    {
        if (_booking is null)
            return;

        _isRetrying = true;

        try
        {
            var result = await BookingService.CreateCheckoutSessionAsync(
                new BookingRequest.CreateCheckoutSession { AccessToken = _booking.AccessToken, Email = _booking.Guest.Email });

            if (!result.IsSuccess)
            {
                Toasts.Error(result.FirstError("Could not start payment. Please try again or choose other dates."));
                return;
            }

            Navigation.NavigateTo(result.Value.CheckoutUrl, forceLoad: true);
        }
        finally
        {
            _isRetrying = false;
        }
    }
}
