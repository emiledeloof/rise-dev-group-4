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

    /// <summary>
    /// Current date and time in the estate's timezone, eg to send e-mails at a decent hour for the guest.
    /// </summary>
    public static DateTime Now() => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, EstateTimeZone).DateTime;

    /// <summary>
    /// Date of a UTC moment in the estate's timezone.
    /// </summary>
    public static DateOnly DateOf(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), EstateTimeZone));
}
