namespace Rise.Client.Bookings;

/// <summary>
/// the ready-made periods of the excel export of the booking matrix, the admin can still change the dates after
/// </summary>
public enum MatrixExportPeriod
{
    /// <summary>the 16 days shown on the matrix page</summary>
    VisibleWindow,
    ThisWeek,
    NextWeek,
    ThisMonth,
    NextMonth,
    /// <summary>the high season, see <see cref="MatrixExportPeriods.SeasonFirstMonth"/></summary>
    Season,
    ThisYear,
    /// <summary>the dates typed by the admin</summary>
    Custom,
}

/// <summary>
/// works out the dates of a <see cref="MatrixExportPeriod"/>, both days included
/// </summary>
public static class MatrixExportPeriods
{
    // TODO: ask the client the real months of the season, april to october is the usual one in corsica
    public const int SeasonFirstMonth = 4;
    public const int SeasonLastMonth = 10;

    /// <summary>every period, in the order of the buttons</summary>
    public static readonly MatrixExportPeriod[] All = Enum.GetValues<MatrixExportPeriod>();

    public static string Label(MatrixExportPeriod period) => period switch
    {
        MatrixExportPeriod.VisibleWindow => "Visible days",
        MatrixExportPeriod.ThisWeek => "This week",
        MatrixExportPeriod.NextWeek => "Next week",
        MatrixExportPeriod.ThisMonth => "This month",
        MatrixExportPeriod.NextMonth => "Next month",
        MatrixExportPeriod.Season => "Season",
        MatrixExportPeriod.ThisYear => "This year",
        _ => "Custom dates",
    };

    /// <summary>
    /// the first and last day of the period, null for the visible window and the custom dates, the page knows those
    /// </summary>
    public static (DateOnly From, DateOnly To)? Dates(MatrixExportPeriod period, DateOnly today)
    {
        // a week starts on monday here, DayOfWeek starts on sunday
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var firstOfMonth = new DateOnly(today.Year, today.Month, 1);

        return period switch
        {
            MatrixExportPeriod.ThisWeek => (monday, monday.AddDays(6)),
            MatrixExportPeriod.NextWeek => (monday.AddDays(7), monday.AddDays(13)),
            // the day before the 1st of the next month, so 28, 29, 30 or 31 comes out right
            MatrixExportPeriod.ThisMonth => (firstOfMonth, firstOfMonth.AddMonths(1).AddDays(-1)),
            MatrixExportPeriod.NextMonth => (firstOfMonth.AddMonths(1), firstOfMonth.AddMonths(2).AddDays(-1)),
            MatrixExportPeriod.Season => SeasonOf(today),
            MatrixExportPeriod.ThisYear => (new DateOnly(today.Year, 1, 1), new DateOnly(today.Year, 12, 31)),
            _ => null,
        };
    }

    // once the season is over, the next one is the one to plan
    private static (DateOnly From, DateOnly To) SeasonOf(DateOnly today)
    {
        var year = today.Month > SeasonLastMonth ? today.Year + 1 : today.Year;
        var from = new DateOnly(year, SeasonFirstMonth, 1);
        var to = new DateOnly(year, SeasonLastMonth, 1).AddMonths(1).AddDays(-1);
        return (from, to);
    }
}
