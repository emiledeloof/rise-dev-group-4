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
    /// all the reviews the admin sees, shown and hidden, the list answers with the shown ones first like the server
    /// </summary>
    public List<ReviewDto.Admin> AdminReviews { get; set; } = [AdminReview(1), AdminReview(2, isPublished: false)];

    /// <summary>
    /// when set, publish, unpublish and delete fail with this error, the list still loads
    /// </summary>
    public string? ChangeError { get; set; }

    /// <summary>
    /// the admin list requests the page sent, to check the paging
    /// </summary>
    public List<ReviewRequest.AdminList> AdminRequests { get; } = [];

    /// <summary>
    /// ids sent to publish, unpublish and delete
    /// </summary>
    public List<int> Published { get; } = [];
    public List<int> Unpublished { get; } = [];
    public List<int> Deleted { get; } = [];

    public Task<Result<ReviewResponse.AdminList>> GetAdminListAsync(ReviewRequest.AdminList request, CancellationToken ctx = default)
    {
        AdminRequests.Add(request);

        if (Error is not null)
            return Task.FromResult<Result<ReviewResponse.AdminList>>(Result.Error(Error));

        var ordered = AdminReviews
            .OrderByDescending(r => r.IsPublished)
            .ThenByDescending(r => r.PublishedAt)
            .ToList();

        return Task.FromResult(Result.Success(new ReviewResponse.AdminList
        {
            Reviews = ordered.Skip(request.Skip).Take(request.Take).Select(Copy).ToList(),
            TotalCount = ordered.Count,
        }));
    }

    public Task<Result> PublishAsync(int reviewId, CancellationToken ctx = default)
        => Change(Published, reviewId, r => r.IsPublished = true);

    public Task<Result> UnpublishAsync(int reviewId, CancellationToken ctx = default)
        => Change(Unpublished, reviewId, r => r.IsPublished = false);

    public Task<Result> DeleteAsync(int reviewId, CancellationToken ctx = default)
        => Change(Deleted, reviewId, r => AdminReviews.Remove(r));

    // like the server, the fake db only changes when the call succeeds
    private Task<Result> Change(List<int> calls, int reviewId, Action<ReviewDto.Admin> apply)
    {
        calls.Add(reviewId);
        if (ChangeError is not null)
            return Task.FromResult<Result>(Result.Error(ChangeError));

        apply(AdminReviews.Single(r => r.Id == reviewId));
        return Task.FromResult(Result.Success());
    }

    // * a copy like a real http answer, the page can't change the fake db by changing its own objects
    private static ReviewDto.Admin Copy(ReviewDto.Admin review) => new()
    {
        Id = review.Id,
        Source = review.Source,
        AuthorName = review.AuthorName,
        Rating = review.Rating,
        Text = review.Text,
        LanguageCode = review.LanguageCode,
        PublishedAt = review.PublishedAt,
        IsPublished = review.IsPublished,
        BookingNumber = review.BookingNumber,
    };

    /// <summary>
    /// the guest reviews sent by the booking page
    /// </summary>
    public List<ReviewRequest.GuestCreate> GuestReviews { get; } = [];

    /// <summary>
    /// when set, sending a guest review fails with this status, eg a conflict when the stay is already reviewed
    /// </summary>
    public ResultStatus? GuestReviewFailure { get; set; }

    public Task<Result<ReviewDto.Guest>> CreateGuestReviewAsync(ReviewRequest.GuestCreate request, CancellationToken ctx = default)
    {
        GuestReviews.Add(request);

        Result<ReviewDto.Guest> result = GuestReviewFailure switch
        {
            null => Result.Success(new ReviewDto.Guest
            {
                Rating = request.Rating,
                Text = request.Text.Trim(),
                AuthorName = request.AuthorName.Trim(),
                IsPublished = false,
            }),
            ResultStatus.Conflict => Result.Conflict(),
            ResultStatus.NotFound => Result.NotFound(),
            _ => Result.Error("The server could not handle the request, please try again."),
        };
        return Task.FromResult(result);
    }

    /// <summary>
    /// shortcut to build an admin review, only the fields a test cares about
    /// </summary>
    public static ReviewDto.Admin AdminReview(int id, bool isPublished = true, ReviewDto.Origin source = ReviewDto.Origin.Direct,
        string? text = null, string? bookingNumber = null) => new()
        {
            BookingNumber = bookingNumber,
            Id = id,
            Source = source,
            AuthorName = $"Guest {id}",
            Rating = 5,
            Text = text ?? $"Review text {id}.",
            LanguageCode = "en",
            PublishedAt = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc).AddDays(-id),
            IsPublished = isPublished,
        };

    /// <summary>
    /// shortcut to build a review, only the fields a test cares about
    /// </summary>
    public static ReviewDto.Summary Review(int id, int rating = 5, ReviewDto.Origin source = ReviewDto.Origin.Direct,
        string? authorUrl = null) => new()
        {
            Id = id,
            Source = source,
            AuthorName = $"Guest {id}",
            AuthorUrl = authorUrl,
            Rating = rating,
            Text = $"Review text {id}.",
            LanguageCode = "en",
            PublishedAt = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc).AddDays(-id),
        };
}
