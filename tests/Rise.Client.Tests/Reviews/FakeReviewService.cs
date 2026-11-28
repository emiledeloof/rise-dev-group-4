using Ardalis.Result;
using Rise.Shared.Reviews;

namespace Rise.Client.Reviews;

/// <summary>
/// fake IReviewService for the page tests, no http call
/// by default it answers with the requested page of AllReviews
/// </summary>
public class FakeReviewService : IReviewService
{
    /// <summary>
    /// the published reviews of the fake db, newest first, 3 by default
    /// </summary>
    public List<ReviewDto.Summary> AllReviews { get; set; } = [Review(1), Review(2), Review(3)];

    /// <summary>
    /// Google rating sent with every page
    /// </summary>
    public decimal? Rating { get; set; }
    public int? RatingCount { get; set; }
    public string? GoogleMapsUrl { get; set; }

    /// <summary>
    /// when set, every call fails with this error
    /// </summary>
    public string? Error { get; set; }

    /// <summary>
    /// the requests the page sent, to check the skip and take
    /// </summary>
    public List<ReviewRequest.List> Requests { get; } = [];

    public Task<Result<ReviewResponse.List>> GetListAsync(ReviewRequest.List request, CancellationToken ctx = default)
    {
        Requests.Add(request);

        if (Error is not null)
            return Task.FromResult<Result<ReviewResponse.List>>(Result.Error(Error));

        return Task.FromResult(Result.Success(new ReviewResponse.List
        {
            Reviews = AllReviews.Skip(request.Skip).Take(request.Take).ToList(),
            TotalCount = AllReviews.Count,
            Rating = Rating,
            RatingCount = RatingCount,
            GoogleMapsUrl = GoogleMapsUrl,
        }));
    }

    /// <summary>
    /// shortcut to build a review, only the fields a test cares about
    /// </summary>
    public static ReviewDto.Summary Review(int id, int rating = 5, ReviewDto.Origin source = ReviewDto.Origin.Direct,
        string? authorUrl = null, string? photoUrl = null) => new()
        {
            Id = id,
            Source = source,
            AuthorName = $"Guest {id}",
            AuthorUrl = authorUrl,
            AuthorPhotoUrl = photoUrl,
            Rating = rating,
            Text = $"Review text {id}.",
            LanguageCode = "en",
            PublishedAt = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc).AddDays(-id),
        };
}
