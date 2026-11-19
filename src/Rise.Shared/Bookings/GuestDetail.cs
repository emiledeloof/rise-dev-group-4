using Destructurama.Attributed;

namespace Rise.Shared.Bookings;

public static partial class BookingRequest
{
    /// <summary>
    /// The guest opens the link from the confirmation, /booking/details/{Token},
    /// and types the email address they booked with to prove the booking is theirs.
    /// </summary>
    public sealed class GuestDetail
    {
        /// <summary>
        /// The access token from the link, 32 hex chars, sent in the body and masked in the logs, GlobalRequestLogger writes every request body at debug level.
        /// </summary>
        [LogMasked]
        public string Token { get; set; } = string.Empty;

        /// <summary>
        /// Sent in the body and not in the url, so it stays out of the browser history, masked in the logs as personal data.
        /// </summary>
        [LogMasked]
        public string Email { get; set; } = string.Empty;

        public class Validator : AbstractValidator<GuestDetail>
        {
            public Validator()
            {
                RuleFor(x => x.Token).NotEmpty().Length(32);
                RuleFor(x => x.Email)
                    .NotEmpty()
                    .WithMessage("Please enter your email address.")
                    .EmailAddress()
                    .WithMessage("Please enter a valid email address.")
                    .MaximumLength(250);
            }
        }
    }
}
