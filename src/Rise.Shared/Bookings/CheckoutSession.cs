using Destructurama.Attributed;

namespace Rise.Shared.Bookings;

/// <summary>
/// Contains requests for booking payment operations.
/// </summary>
public static partial class BookingRequest
{
    /// <summary>
    /// Requests a Stripe Checkout Session for an existing booking.
    /// </summary>
    // ! the link token and the email prove the caller is the guest, like every anonymous access to a booking (docs/GDPR.md),
    // a booking id can be guessed (1, 2, 3...)
    public sealed class CreateCheckoutSession
    {
        /// <summary>
        /// link token of the booking, 32 hex chars, the guest gets it when the booking is created; sent in the body and masked in the logs, never in the url
        /// </summary>
        [LogMasked]
        public string AccessToken { get; set; } = string.Empty;

        /// <summary>
        /// email the guest booked with, sent in the body and masked in the logs as personal data
        /// </summary>
        [LogMasked]
        public string Email { get; set; } = string.Empty;

        /// <summary>
        /// a token and an email are required, the service answers NotFound when they don't match a booking
        /// </summary>
        public class Validator : AbstractValidator<CreateCheckoutSession>
        {
            public Validator()
            {
                RuleFor(x => x.AccessToken).NotEmpty().Length(32);
                RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(250);
            }
        }
    }
}

/// <summary>
/// Contains responses for booking payment operations.
/// </summary>
public static partial class BookingResponse
{
    /// <summary>
    /// Contains the URL and identifier of a Stripe Checkout Session.
    /// </summary>
    public sealed class CheckoutSession
    {
        /// <summary>
        /// Gets or sets the URL where the customer should complete payment.
        /// </summary>
        public required string CheckoutUrl { get; init; }

        /// <summary>
        /// Gets or sets the Stripe Checkout Session identifier.
        /// </summary>
        public required string SessionId { get; init; }
    }
}
