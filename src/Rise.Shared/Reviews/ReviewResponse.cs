namespace Rise.Shared.Reviews;

/// <summary>
/// answers of the review endpoints
/// </summary>
public static class ReviewResponse
{
    /// <summary>
    /// one page of the published reviews with the totals
    /// </summary>
    public class List
    {
        // the reviews of the page, newest first, empty when there are none
        public IReadOnlyList<ReviewDto.Summary> Reviews { get; set; } = [];

        // nb of published reviews in the db, more than Skip + Reviews.Count means a next page
        public int TotalCount { get; set; }

        // overall rating on Google, null when the sync never ran or Google has no ratings yet, never a 0.0
        public decimal? Rating { get; set; }

        // nb of ratings on Google, null together with Rating
        public int? RatingCount { get; set; }

        // page of the estate on Google Maps with all its reviews, null when unknown
        public string? GoogleMapsUrl { get; set; }
    }

    /// <summary>
    /// one page of all the reviews for the admin
    /// </summary>
    public class AdminList
    {
        // the reviews of the page, shown ones first, empty when there are none
        public IReadOnlyList<ReviewDto.Admin> Reviews { get; set; } = [];

        // nb of reviews in the db, more than Skip + Reviews.Count means a next page
        public int TotalCount { get; set; }
    }
}
