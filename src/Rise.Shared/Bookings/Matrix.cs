using FluentValidation;

namespace Rise.Shared.Bookings;

public static partial class BookingRequest
{
    /// <summary>
    /// Parameters for the admin booking matrix: the start of the visible date window and its width.
    /// </summary>
    public sealed class Matrix
    {
        /// <summary>
        /// First day shown in the calendar grid (inclusive). Defaults to yesterday so today is
        /// always visible.
        /// </summary>
        public DateOnly WindowStart { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

        /// <summary>
        /// Number of days to display. Default is 16 (matching the reference design).
        /// </summary>
        public int WindowDays { get; set; } = 16;
    }

    /// <summary>
    /// the period of the excel export of the matrix, both days included,
    /// with the sheets and the booking statuses the admin wants in the file, everything by default
    /// </summary>
    public sealed class MatrixExport
    {
        /// <summary>
        /// a year at most, a longer file is too big to read and too heavy to build
        /// </summary>
        public const int MaxDays = 366;

        /// <summary>first day of the export</summary>
        public DateOnly From { get; set; }

        /// <summary>last day of the export, included</summary>
        public DateOnly To { get; set; }

        /// <summary>the days of the period, From and To included</summary>
        public int Days => To.DayNumber - From.DayNumber + 1;

        /// <summary>the matrix sheet, the grid of the rooms with the occupancy of each day</summary>
        public bool IncludeGrid { get; set; } = true;

        /// <summary>the bookings sheet, one line per booked room</summary>
        public bool IncludeBookings { get; set; } = true;

        /// <summary>the closures sheet, the closed rooms and why</summary>
        public bool IncludeClosures { get; set; } = true;

        /// <summary>paid bookings</summary>
        public bool IncludeOccupied { get; set; } = true;

        /// <summary>bookings not paid yet</summary>
        public bool IncludeTemporary { get; set; } = true;

        /// <summary>bookings whose bill is closed</summary>
        public bool IncludeSettled { get; set; } = true;

        /// <summary>
        /// false when the status of the booking is unticked, a free or closed day is never a booking
        /// </summary>
        public bool Shows(CellStatus status) => status switch
        {
            CellStatus.Occupied => IncludeOccupied,
            CellStatus.Temporary => IncludeTemporary,
            CellStatus.Settled => IncludeSettled,
            _ => true,
        };

        /// <summary>
        /// the query string of the export url, e.g. ?from=2026-12-01&amp;to=2026-12-31&amp;includeGrid=true…
        /// </summary>
        public override string ToString()
            => $"?from={From:yyyy-MM-dd}&to={To:yyyy-MM-dd}"
               + $"&includeGrid={Flag(IncludeGrid)}&includeBookings={Flag(IncludeBookings)}&includeClosures={Flag(IncludeClosures)}"
               + $"&includeOccupied={Flag(IncludeOccupied)}&includeTemporary={Flag(IncludeTemporary)}&includeSettled={Flag(IncludeSettled)}";

        private static string Flag(bool value) => value ? "true" : "false";

        public class Validator : AbstractValidator<MatrixExport>
        {
            public Validator()
            {
                RuleFor(x => x.From)
                    .NotEmpty().WithMessage("The start date is required.");

                RuleFor(x => x.To)
                    .NotEmpty().WithMessage("The end date is required.")
                    .GreaterThanOrEqualTo(x => x.From).WithMessage("The end date can't be before the start date.");

                // only checked once the dates are in the right order, else both messages say the same thing
                RuleFor(x => x.Days)
                    .LessThanOrEqualTo(MaxDays).WithMessage($"The export can cover {MaxDays} days at most.")
                    .When(x => x.To >= x.From);

                // the date errors come 1st, the page shows the 1st error only
                RuleFor(x => x)
                    .Must(x => x.IncludeGrid || x.IncludeBookings || x.IncludeClosures)
                    .WithName("Sheets")
                    .WithMessage("Pick at least one thing to export.");

                // the closures sheet has no booking, so it needs no status
                RuleFor(x => x)
                    .Must(x => x.IncludeOccupied || x.IncludeTemporary || x.IncludeSettled)
                    .When(x => x.IncludeGrid || x.IncludeBookings)
                    .WithName("Statuses")
                    .WithMessage("Pick at least one booking status.");
            }
        }
    }
}

public static partial class BookingResponse
{
    /// <summary>
    /// The full booking matrix: all rooms as rows, each with the bookings that fall inside the window.
    /// </summary>
    public sealed class Matrix
    {
        public required DateOnly WindowStart { get; init; }
        public required int WindowDays { get; init; }
        public required List<BookingDto.MatrixRow> Rows { get; init; }
    }
}