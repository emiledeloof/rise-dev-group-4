namespace Rise.Services.Reviews;

/// <summary>
/// settings of the daily review e-mail, bound from the ReviewRequests section
/// </summary>
public class ReviewRequestOptions
{
    public const string SectionName = "ReviewRequests";

    /// <summary>
    /// false turns the review e-mails off
    /// </summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// hour (estate time, 0-23) from which the e-mails of the day go out, so the guests don't get them in the night, checked at startup
    /// </summary>
    public int SendFromHour { get; init; } = 10;

    /// <summary>
    /// time between two checks, every check sends what is due and not sent yet, so a restart or a missed check is caught up
    /// </summary>
    public TimeSpan CheckInterval { get; init; } = TimeSpan.FromHours(1);
}
