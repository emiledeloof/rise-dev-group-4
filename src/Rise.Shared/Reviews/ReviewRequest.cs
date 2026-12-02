namespace Rise.Shared.Reviews;

/// <summary>
/// requests sent by the landing page, the reviews page and the admin reviews page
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
}
