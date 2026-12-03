namespace Rise.Domain.Reviews;

/// <summary>
/// where a <see cref="Review"/> comes from
/// </summary>
public enum ReviewSource
{
    /// <summary>
    /// written for the estate itself: by a guest on their booking page after the stay, or the demo reviews of the seeder
    /// </summary>
    Direct,

    /// <summary>
    /// fetched from the Google Places API by the review sync
    /// </summary>
    Google,
}
