using System.Text.Json.Serialization;

namespace Rise.Services.Reviews.Google;

/// <summary>
/// the part of the Place Details (New) answer we ask with the field mask
/// see https://developers.google.com/maps/documentation/places/web-service/reference/rest/v1/places
/// </summary>
public sealed record GooglePlaceDetails
{
    // average of all the ratings, missing when the place has none
    [JsonPropertyName("rating")]
    public decimal? Rating { get; init; }

    [JsonPropertyName("userRatingCount")]
    public int? UserRatingCount { get; init; }

    [JsonPropertyName("googleMapsUri")]
    public string? GoogleMapsUri { get; init; }

    // at most 5, missing when the place has none
    [JsonPropertyName("reviews")]
    public IReadOnlyList<GoogleReview>? Reviews { get; init; }
}

/// <summary>
/// one review of the answer
/// </summary>
public sealed record GoogleReview
{
    // eg places/{placeId}/reviews/{reviewId}, stays the same when the author edits the review
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("rating")]
    public int Rating { get; init; }

    // translated text, only used when there is no original text
    [JsonPropertyName("text")]
    public GoogleLocalizedText? Text { get; init; }

    // text in the language the author wrote it in
    [JsonPropertyName("originalText")]
    public GoogleLocalizedText? OriginalText { get; init; }

    [JsonPropertyName("authorAttribution")]
    public GoogleAuthorAttribution? AuthorAttribution { get; init; }

    [JsonPropertyName("publishTime")]
    public DateTimeOffset? PublishTime { get; init; }
}

public sealed record GoogleLocalizedText
{
    [JsonPropertyName("text")]
    public string? Text { get; init; }

    [JsonPropertyName("languageCode")]
    public string? LanguageCode { get; init; }
}

public sealed record GoogleAuthorAttribution
{
    [JsonPropertyName("displayName")]
    public string? DisplayName { get; init; }

    // profile of the author on Google Maps
    [JsonPropertyName("uri")]
    public string? Uri { get; init; }

    // ! photoUri is deliberately not read: showing it would send the IP of every visitor to Google and
    // Google does not allow caching it, the card shows the initial of the author instead (see docs/GDPR.md)
}
