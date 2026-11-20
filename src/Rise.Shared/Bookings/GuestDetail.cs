using Destructurama.Attributed;

namespace Rise.Shared.Bookings;

public static partial class BookingRequest
{
    /// <summary>
    /// The guest opens the link from the confirmation, /booking/details/{Token},
    /// and types the email address they booked with to prove the booking is theirs.
    /// </summary>
    public class GuestDetail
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

    /// <summary>
    /// The guest cancels one or more rooms from the booking page, with the same link and email as <see cref="GuestDetail"/>.
    /// ! no refund and no reason here, unlike the admin's <see cref="Cancel"/>: the server decides both, a guest could send any amount
    /// </summary>
    public sealed class GuestCancel : GuestDetail
    {
        /// <summary>
        /// The booked rooms to cancel, the ids of <see cref="BookingDto.BookingRoomDto.Id"/>.
        /// </summary>
        public List<int> BookingRoomIds { get; set; } = [];

        /// <summary>
        /// New nb of guests, only when the current nb doesn't fit in the remaining rooms, null keeps the current nb.
        /// </summary>
        public int? Adults { get; set; }

        public new class Validator : AbstractValidator<GuestCancel>
        {
            public Validator()
            {
                // token and email are checked the same way as when the guest opens the booking
                Include(new GuestDetail.Validator());
                RuleFor(x => x.BookingRoomIds)
                    .NotEmpty()
                    .WithMessage("Please select at least one room to cancel.")
                    .Must(ids => ids.Distinct().Count() == ids.Count)
                    .WithMessage("A room can only be cancelled once.");
                RuleFor(x => x.Adults)
                    .GreaterThanOrEqualTo(1)
                    .When(x => x.Adults is not null)
                    .WithMessage("Please enter at least 1 guest.");
            }
        }
    }
}
