using Shouldly;

namespace Rise.Client.Bookings;

/// <summary>
/// tests for <see cref="MatrixExportPeriods"/>, the dates behind the period buttons of the excel export
/// </summary>
public class MatrixExportPeriodsShould
{
    // a friday
    private static readonly DateOnly Today = new(2026, 11, 27);

    private static (DateOnly From, DateOnly To) Dates(MatrixExportPeriod period, DateOnly today)
        => MatrixExportPeriods.Dates(period, today)!.Value;

    [Fact]
    public void StartTheWeekOnMonday()
    {
        Dates(MatrixExportPeriod.ThisWeek, Today).ShouldBe((new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 29)));
    }

    [Fact]
    public void KeepASundayInItsOwnWeek()
    {
        // DayOfWeek starts on sunday, the sunday still belongs to the week that started on monday
        Dates(MatrixExportPeriod.ThisWeek, new DateOnly(2026, 11, 29)).ShouldBe((new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 29)));
    }

    [Fact]
    public void GiveTheWeekAfter()
    {
        Dates(MatrixExportPeriod.NextWeek, Today).ShouldBe((new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 6)));
    }

    [Fact]
    public void GiveTheWholeMonth()
    {
        Dates(MatrixExportPeriod.ThisMonth, Today).ShouldBe((new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)));
    }

    [Fact]
    public void GoIntoNextYearForNextMonthInDecember()
    {
        Dates(MatrixExportPeriod.NextMonth, new DateOnly(2026, 12, 15)).ShouldBe((new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31)));
    }

    [Fact]
    public void EndFebruaryOnThe29thInALeapYear()
    {
        Dates(MatrixExportPeriod.NextMonth, new DateOnly(2028, 1, 10)).ShouldBe((new DateOnly(2028, 2, 1), new DateOnly(2028, 2, 29)));
    }

    [Fact]
    public void GiveTheCurrentSeasonDuringIt()
    {
        Dates(MatrixExportPeriod.Season, new DateOnly(2026, 7, 14)).ShouldBe((new DateOnly(2026, 4, 1), new DateOnly(2026, 10, 31)));
    }

    [Fact]
    public void GiveTheNextSeasonOnceTheSeasonIsOver()
    {
        Dates(MatrixExportPeriod.Season, Today).ShouldBe((new DateOnly(2027, 4, 1), new DateOnly(2027, 10, 31)));
    }

    [Fact]
    public void GiveTheWholeYear()
    {
        Dates(MatrixExportPeriod.ThisYear, Today).ShouldBe((new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)));
    }

    [Theory]
    [InlineData(MatrixExportPeriod.VisibleWindow)]
    [InlineData(MatrixExportPeriod.Custom)]
    public void LeaveTheDatesToThePage(MatrixExportPeriod period)
    {
        MatrixExportPeriods.Dates(period, Today).ShouldBeNull();
    }

    [Fact]
    public void FitEveryPeriodInOneExport()
    {
        // a leap year is the longest one, it must still pass the validator
        var leapYear = new DateOnly(2028, 6, 1);
        // * the visible window and the custom dates have no fixed dates, the page knows those
        var ranges = MatrixExportPeriods.All
            .Select(period => MatrixExportPeriods.Dates(period, leapYear))
            .OfType<(DateOnly From, DateOnly To)>()
            .ToList();

        ranges.ShouldNotBeEmpty();
        ranges.ShouldAllBe(x => x.To.DayNumber - x.From.DayNumber + 1 <= Rise.Shared.Bookings.BookingRequest.MatrixExport.MaxDays);
    }
}
