using Destructurama.Attributed;

namespace Rise.Services.Reviews.Google;

/// <summary>
/// settings of the Google Places API, bound from the GooglePlaces section
/// ! ApiKey is a secret: user secrets in development, the env var GooglePlaces__ApiKey elsewhere, never in appsettings
/// without PlaceId and ApiKey the review sync stays off
/// </summary>
public class GooglePlacesOptions
{
    public const string SectionName = "GooglePlaces";

    /// <summary>
    /// Google place id of the estate
    /// </summary>
    public string? PlaceId { get; init; }

    /// <summary>
    /// api key restricted to the Places API (New)
    /// </summary>
    [NotLogged]
    public string? ApiKey { get; init; }

    /// <summary>
    /// time between two syncs, once a day by default
    /// </summary>
    public TimeSpan SyncInterval { get; init; } = TimeSpan.FromHours(24);

    /// <summary>
    /// true when the sync can call Google
    /// </summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(PlaceId) && !string.IsNullOrWhiteSpace(ApiKey);
}
