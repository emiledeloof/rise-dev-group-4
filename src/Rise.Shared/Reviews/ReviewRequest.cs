using Destructurama.Attributed;
using Rise.Shared.Bookings;

namespace Rise.Shared.Reviews;

/// <summary>
/// requests sent by the landing page, the reviews page, the admin reviews page and the booking page of the guest
/// </summary>
public static class ReviewRequest
{
    /// <summary>
    /// one page of the published reviews, newest first
    /// </summary>
    public class List
    {
        /// <summary>
        /// nb of reviews to skip, for the load more btn of the reviews page
        /// </summary>
        public int Skip { get; set; }

        /// <summary>
        /// max nb of reviews in the answer, 3 by default, one row of cards on the landing page
        /// </summary>
        public int Take { get; set; } = 3;

        /// <summary>
        /// query string of the request, eg ?skip=0&amp;take=3
        /// </summary>
        public override string ToString() => $"?skip={Skip}&take={Take}";

        /// <summary>
        /// rules for a valid list request, same rules on the client and on the server
        /// </summary>
        public class Validator : AbstractValidator<List>
        {
            public const int MaxTake = 20;

            public Validator()
            {
                RuleFor(x => x.Skip)
                    .GreaterThanOrEqualTo(0)
                    .WithMessage("Skip cannot be negative.");

                // never more than MaxTake, so a call can't ask for the whole table
                RuleFor(x => x.Take)
                    .InclusiveBetween(1, MaxTake)
                    .WithMessage($"Take must be between 1 and {MaxTake}.");
            }
        }
    }

    /// <summary>
    /// one page of all the reviews for the admin, the shown ones first and the hidden ones at the back, newest first in each
    /// </summary>
    public class AdminList
    {
        /// <summary>
        /// nb of reviews to skip, for the load more btn
        /// </summary>
        public int Skip { get; set; }

        /// <summary>
        /// max nb of reviews in the answer
        /// </summary>
        public int Take { get; set; } = 20;

        /// <summary>
        /// query string of the request, eg ?skip=0&amp;take=20
        /// </summary>
        public override string ToString() => $"?skip={Skip}&take={Take}";

        /// <summary>
        /// rules for a valid admin list request, same rules on the client and on the server
        /// </summary>
        public class Validator : AbstractValidator<AdminList>
        {
            public const int MaxTake = 50;

            public Validator()
            {
                RuleFor(x => x.Skip)
                    .GreaterThanOrEqualTo(0)
                    .WithMessage("Skip cannot be negative.");

                RuleFor(x => x.Take)
                    .InclusiveBetween(1, MaxTake)
                    .WithMessage($"Take must be between 1 and {MaxTake}.");
            }
        }
    }

    /// <summary>
    /// the guest reviews their stay on the booking page, guests have no account,
    /// so the link and the email are the proof like for <see cref="BookingRequest.GuestDetail"/>
    /// </summary>
    public sealed class GuestCreate : BookingRequest.GuestDetail
    {
        public const int AuthorNameMaxLength = 100;
        public const int TextMaxLength = 4000;
        public const int MinRating = 1;
        public const int MaxRating = 5;

        /// <summary>
        /// nb of stars, 1 to 5, 0 until the guest picks one
        /// </summary>
        public int Rating { get; set; }

        /// <summary>
        /// what the guest thought of the stay, shown on the website once an admin publishes it
        /// </summary>
        [LogMasked]
        public string Text { get; set; } = string.Empty;

        /// <summary>
        /// the name the guest wants to be shown with, eg only the first name
        /// </summary>
        [LogMasked]
        public string AuthorName { get; set; } = string.Empty;

        /// <summary>
        /// the guest agrees that the review and the name are shown on the website, a review is never sent without it
        /// </summary>
        public bool ConsentToPublish { get; set; }

        public new class Validator : AbstractValidator<GuestCreate>
        {
            public Validator()
            {
                // token and email are checked the same way as when the guest opens the booking
                Include(new BookingRequest.GuestDetail.Validator());
                RuleFor(x => x.Rating)
                    .InclusiveBetween(MinRating, MaxRating)
                    .WithMessage("Please choose between 1 and 5 stars.");
                RuleFor(x => x.Text)
                    .NotEmpty()
                    .WithMessage("Please tell us about your stay.")
                    .MaximumLength(TextMaxLength)
                    .WithMessage($"Your review can be at most {TextMaxLength} characters.");
                RuleFor(x => x.AuthorName)
                    .NotEmpty()
                    .WithMessage("Please enter the name to show with your review.")
                    .MaximumLength(AuthorNameMaxLength)
                    .WithMessage($"The name can be at most {AuthorNameMaxLength} characters.");
                RuleFor(x => x.ConsentToPublish)
                    .Equal(true)
                    .WithMessage("Please agree that your review may be shown on our website.");
            }
        }
    }
}
