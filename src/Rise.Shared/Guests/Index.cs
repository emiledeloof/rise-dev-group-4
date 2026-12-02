using Rise.Shared.Common;

namespace Rise.Shared.Guests;

public static partial class GuestRequest
{
    /// <summary>
    /// a page of the admin guest list, the search term looks in the name, email and phone
    /// </summary>
    public sealed class Index : QueryRequest.SkipTake
    {
        /// <summary>longest search, the same for the list, the search box and the printed or exported files</summary>
        public const int MaxSearchLength = 100;

        /// <summary>the reason given when the search is longer than <see cref="MaxSearchLength"/></summary>
        public static readonly string SearchTooLongMessage = $"The search cannot exceed {MaxSearchLength} characters.";

        /// <summary>
        /// limits of a page, the admin page asks for 10 at a time
        /// </summary>
        public class Validator : AbstractValidator<Index>
        {
            public Validator()
            {
                RuleFor(x => x.Skip).GreaterThanOrEqualTo(0);
                RuleFor(x => x.Take).InclusiveBetween(1, 100);
                RuleFor(x => x.SearchTerm)
                    .MaximumLength(MaxSearchLength)
                    .WithMessage(SearchTooLongMessage);
            }
        }
    }
}

public static partial class GuestResponse
{
    /// <summary>
    /// a page of guests and how many guests match the search in total, for the paging
    /// </summary>
    public class Index
    {
        public IReadOnlyList<GuestDto.Index> Guests { get; init; } = [];

        public int TotalCount { get; init; }
    }
}

/// <summary>
/// guest data sent from the server to the client
/// </summary>
public static class GuestDto
{
    /// <summary>
    /// one row of the admin guest list
    /// </summary>
    public class Index
    {
        public required int Id { get; init; }

        /// <summary>full name, first and last name together</summary>
        public required string Name { get; init; }

        public required string Email { get; init; }

        public required string Phone { get; init; }

        /// <summary>completed stays: bookings that still have a room and whose check-out day has come, a fully cancelled or upcoming booking does not count</summary>
        public int StayCount { get; init; }

        /// <summary>arrival of the latest booking that still has a room, null when the guest has none</summary>
        public DateOnly? LastCheckIn { get; init; }

        /// <summary>departure of the latest booking that still has a room, null when the guest has none</summary>
        public DateOnly? LastCheckOut { get; init; }

        /// <summary>true when a booking that still has a room covers today, the guest is at the estate now</summary>
        public bool IsStaying { get; init; }

        /// <summary>
        /// what the latest stay is on that day, the same words on the list page and the printed list
        /// the latest booking can still be ahead or going on, then it is no last stay yet
        /// </summary>
        public string StayLabel(DateOnly today)
        {
            if (LastCheckIn > today)
                return "Upcoming stay";

            return LastCheckOut > today ? "Current stay" : "Last stay";
        }

        /// <summary>true when the admin allowed this guest to pay on site at checkout</summary>
        public bool CanPayOnSite { get; set; }
    }
}
