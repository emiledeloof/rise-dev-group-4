namespace Rise.Shared.Bookings;

/// <summary>
/// Provides public guest booking, checkout, confirmation, and self-service operations.
/// </summary>
public interface IBookingService
{
    Task<Result<BookingResponse.CheckoutSession>> CreateCheckoutSessionAsync(
        BookingRequest.CreateCheckoutSession request,
        CancellationToken cancellationToken = default);

    Task<Result<BookingResponse.Create>> CreateAsync(BookingRequest.Create request, CancellationToken ctx = default);

    /// <summary>
    /// Returns the booking for the guest when the token from the link and the email address both match, otherwise NotFound.
    /// </summary>
    Task<Result<BookingDto.GuestDetail>> GetGuestDetailAsync(BookingRequest.GuestDetail request, CancellationToken ctx = default);

    /// <summary>
    /// The guest cancels rooms of their booking, with the same link and email check as <see cref="GetGuestDetailAsync"/>.
    /// Returns the booking as it is after the cancellation.
    /// </summary>
    Task<Result<BookingDto.GuestDetail>> GuestCancelAsync(BookingRequest.GuestCancel request, CancellationToken ctx = default);

    Task<Result<BookingDto.Detail>> GetDetailByCheckoutSessionAsync(
        string checkoutSessionId,
        CancellationToken ctx = default);

    /// <summary>
    /// The confirmation of a booking without Stripe, eg pay on site, with the same link and email check as <see cref="GetGuestDetailAsync"/>.
    /// </summary>
    Task<Result<BookingDto.Detail>> GetConfirmationAsync(BookingRequest.GuestDetail request, CancellationToken ctx = default);
}