namespace Rise.Domain.Reviews;

/// <summary>
/// overall rating of the estate on Google, one row kept up to date by the review sync
/// Google only sends 5 reviews, so this is the real average and count of all the reviews
/// </summary>
public class PlaceRating : Entity
{
    public const int SingletonId = 1;

    /// <summary>
    /// average nb of stars on Google, 0 to 5
    /// </summary>
    public decimal Rating { get; private set; }

    /// <summary>
    /// nb of ratings on Google
    /// </summary>
    public int RatingCount { get; private set; }

    /// <summary>
    /// page of the estate on Google Maps, where the guest reads all the reviews
    /// </summary>
    public string? GoogleMapsUrl { get; private set; }

    /// <summary>
    /// last time the sync got the rating from Google, utc
    /// </summary>
    public DateTime FetchedAt { get; private set; }

    /// <summary>
    /// Entity Framework Core Constructor
    /// </summary>
    private PlaceRating()
    {
    }

    public PlaceRating(decimal rating, int ratingCount, string? googleMapsUrl, DateTime fetchedAt)
    {
        Id = SingletonId;
        Update(rating, ratingCount, googleMapsUrl, fetchedAt);
    }

    /// <summary>
    /// takes the latest rating from Google
    /// </summary>
    public void Update(decimal rating, int ratingCount, string? googleMapsUrl, DateTime fetchedAt)
    {
        Rating = Guard.Against.OutOfRange(rating, nameof(rating), 0m, 5m);
        RatingCount = Guard.Against.Negative(ratingCount, nameof(ratingCount));

        if (fetchedAt.Kind != DateTimeKind.Utc)
            throw new ArgumentException("The fetch date must be in UTC.", nameof(fetchedAt));
        FetchedAt = fetchedAt;

        if (string.IsNullOrWhiteSpace(googleMapsUrl))
        {
            GoogleMapsUrl = null;
            return;
        }

        // ! ends up in an href, so only an absolute https url
        if (!Uri.TryCreate(googleMapsUrl.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("The Google Maps url must be an absolute https url.", nameof(googleMapsUrl));
        GoogleMapsUrl = Guard.Against.StringTooLong(uri.ToString(), Review.UrlMaxLength, nameof(googleMapsUrl));
    }
}
