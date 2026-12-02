namespace Rise.Domain.Reviews;

/// <summary>
/// a review of a guest about the estate, shown on the landing page and the reviews page
/// the Google reviews are a copy kept up to date by the review sync, see <see cref="ExternalId"/>
/// </summary>
public class Review : Entity
{
    public const int AuthorNameMaxLength = 100;
    public const int TextMaxLength = 4000;
    public const int ExternalIdMaxLength = 300;
    public const int UrlMaxLength = 2000;
    public const int LanguageCodeMaxLength = 10;
    public const int MinRating = 1;
    public const int MaxRating = 5;

    /// <summary>
    /// where the review comes from
    /// </summary>
    public ReviewSource Source { get; private set; }

    /// <summary>
    /// id of the review at its source, eg places/{placeId}/reviews/{reviewId} for Google, null for a direct review
    /// the sync finds the review back with it
    /// </summary>
    public string? ExternalId { get; private set; }

    private string _authorName = string.Empty;

    /// <summary>
    /// name of the guest as shown at the source
    /// </summary>
    public string AuthorName
    {
        get => _authorName;
        private set
        {
            var name = Guard.Against.NullOrWhiteSpace(value, nameof(AuthorName)).Trim();
            _authorName = Guard.Against.StringTooLong(name, AuthorNameMaxLength, nameof(AuthorName));
        }
    }

    /// <summary>
    /// profile page of the author at the source, the attribution link Google asks for
    /// </summary>
    public string? AuthorUrl { get; private set; }

    private int _rating;

    /// <summary>
    /// nb of stars, 1 to 5
    /// </summary>
    public int Rating
    {
        get => _rating;
        private set => _rating = Guard.Against.OutOfRange(value, nameof(Rating), MinRating, MaxRating);
    }

    private string _text = string.Empty;

    /// <summary>
    /// the review in the language it was written in
    /// </summary>
    public string Text
    {
        get => _text;
        private set
        {
            var text = Guard.Against.NullOrWhiteSpace(value, nameof(Text)).Trim();
            _text = Guard.Against.StringTooLong(text, TextMaxLength, nameof(Text));
        }
    }

    /// <summary>
    /// language the review was written in, eg en or it, null when the source does not say
    /// </summary>
    public string? LanguageCode { get; private set; }

    private DateTime _publishedAt;

    /// <summary>
    /// when the author wrote the review, always utc
    /// </summary>
    public DateTime PublishedAt
    {
        get => _publishedAt;
        private set
        {
            if (value.Kind != DateTimeKind.Utc)
                throw new ArgumentException("The publish date must be in UTC.", nameof(PublishedAt));
            _publishedAt = value;
        }
    }

    /// <summary>
    /// only published reviews are shown to the guests
    /// </summary>
    public bool IsPublished { get; private set; } = true;

    /// <summary>
    /// Entity Framework Core Constructor
    /// </summary>
    private Review()
    {
    }

    /// <summary>
    /// creates a published review
    /// </summary>
    public Review(ReviewSource source, string authorName, int rating, string text, DateTime publishedAt,
        string? externalId = null, string? authorUrl = null, string? languageCode = null)
    {
        if (source != ReviewSource.Direct)
            Guard.Against.NullOrWhiteSpace(externalId, nameof(externalId), "A review from an external source needs its external id.");

        Source = source;
        ExternalId = externalId is null ? null : Guard.Against.StringTooLong(externalId.Trim(), ExternalIdMaxLength, nameof(externalId));
        UpdateContent(authorName, rating, text, publishedAt, authorUrl, languageCode);
    }

    /// <summary>
    /// takes the latest version of the review from its source, eg when the author edited it on Google
    /// </summary>
    public void UpdateContent(string authorName, int rating, string text, DateTime publishedAt,
        string? authorUrl, string? languageCode)
    {
        AuthorName = authorName;
        Rating = rating;
        Text = text;
        PublishedAt = publishedAt;
        AuthorUrl = HttpsUrlOrNull(authorUrl, nameof(authorUrl));
        LanguageCode = string.IsNullOrWhiteSpace(languageCode)
            ? null
            : Guard.Against.StringTooLong(languageCode.Trim(), LanguageCodeMaxLength, nameof(languageCode));
    }

    /// <summary>
    /// shows the review to the guests
    /// </summary>
    public void Publish() => IsPublished = true;

    /// <summary>
    /// hides the review from the guests
    /// </summary>
    public void Unpublish() => IsPublished = false;

    /// <summary>
    /// placeholder for the name and the text of a redacted review, the columns are required
    /// </summary>
    public const string RedactedPlaceholder = "[deleted]";

    /// <summary>
    /// true once <see cref="Redact"/> cleared the content
    /// </summary>
    public bool IsRedacted => AuthorName == RedactedPlaceholder && Text == RedactedPlaceholder;

    /// <summary>
    /// clears the personal data of a review deleted by the admin, or hidden by the admin and left out by Google (gdpr art. 5(1)(c)),
    /// only the source, the external id, the rating and the date stay, so the sync remembers the choice of the admin
    /// </summary>
    public void Redact()
    {
        if (Source == ReviewSource.Direct)
            throw new InvalidOperationException("A direct review is deleted for real, it is never redacted.");

        AuthorName = RedactedPlaceholder;
        Text = RedactedPlaceholder;
        AuthorUrl = null;
        LanguageCode = null;
        IsPublished = false;
    }

    // ! the url comes from an external source and ends up in an href, so only absolute https urls, never eg javascript:
    private static string? HttpsUrlOrNull(string? url, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        var trimmed = Guard.Against.StringTooLong(url.Trim(), UrlMaxLength, parameterName);
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("The url must be an absolute https url.", parameterName);

        return trimmed;
    }
}
