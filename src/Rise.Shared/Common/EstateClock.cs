namespace Rise.Shared.Common;

/// <summary>
/// The estate is in Sardinia, so "today" is the date in Europe/Rome, not the date of the server or browser.
/// </summary>
public static class EstateClock
{
    private static readonly TimeZoneInfo EstateTimeZone = ResolveEstateTimeZone();

    private static TimeZoneInfo ResolveEstateTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");
        }
        catch
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time");
            }
            catch
            {
                return TimeZoneInfo.Utc;
            }
        }
    }

    /// <summary>
    /// Current date in the estate's timezone, the same on client and server whatever the host timezone is.
    /// </summary>
    public static DateOnly Today() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, EstateTimeZone).DateTime);
}
