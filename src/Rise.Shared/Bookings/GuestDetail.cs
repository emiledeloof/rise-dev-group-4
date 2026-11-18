namespace Rise.Shared.Bookings;

public static partial class BookingRequest
{
    /// <summary>
    /// A guest without the link looks up their booking on /booking/details by its booking number,
    /// the email address of the booking proves it is theirs.
    /// </summary>
    public sealed class GuestDetail
    {
        /// <summary>
        /// eg 20261012-SVM-000042, the guest may type it in lowercase or with spaces, the server normalises it.
        /// </summary>
        public string BookingNumber { get; set; } = string.Empty;

        /// <summary>
        /// Sent in the body and not in the url, so it doesn't end up in logs or the browser history.
        /// </summary>
        public string Email { get; set; } = string.Empty;

        public class Validator : AbstractValidator<GuestDetail>
        {
            public Validator()
            {
                RuleFor(x => x.BookingNumber)
                    .NotEmpty()
                    .WithMessage("Please enter your booking number.")
                    .MaximumLength(20);
                RuleFor(x => x.Email)
                    .NotEmpty()
                    .WithMessage("Please enter your email address.")
                    .EmailAddress()
                    .WithMessage("Please enter a valid email address.")
                    .MaximumLength(250);
            }
        }
    }

    /// <summary>
    /// The guest opens the link from the confirmation, /booking/details/{Token}, the token alone shows the booking.
    /// </summary>
    public sealed class GuestDetailByToken
    {
        /// <summary>
        /// 32 hex chars, sent in the body so it doesn't end up in the server logs.
        /// </summary>
        public string Token { get; set; } = string.Empty;

        public class Validator : AbstractValidator<GuestDetailByToken>
        {
            public Validator()
            {
                RuleFor(x => x.Token).NotEmpty().Length(32);
            }
        }
    }
}
