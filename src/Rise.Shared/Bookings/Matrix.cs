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
    /// the period of the excel export of the matrix, both days included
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