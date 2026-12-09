namespace Rise.Shared.Reviews;

/// <summary>
/// contract for the guest reviews, implemented by the server (db) and the client (http)
/// </summary>
public interface IReviewService
{
    /// <summary>
    /// one page of the published reviews, newest first, with the Google rating
    /// a success with an empty list when there are no reviews, so the pages can tell it from an error
    /// </summary>
    Task<Result<ReviewResponse.List>> GetListAsync(ReviewRequest.List request, CancellationToken ctx = default);

    /// <summary>
    /// one page of all the reviews for the admin, the shown ones first and the hidden ones at the back, never the deleted ones
    /// </summary>
    Task<Result<ReviewResponse.AdminList>> GetAdminListAsync(ReviewRequest.AdminList request, CancellationToken ctx = default);

    /// <summary>
    /// shows the review on the website, not found when it does not exist or was deleted
    /// </summary>
    Task<Result> PublishAsync(int reviewId, CancellationToken ctx = default);

    /// <summary>
    /// hides the review from the website, not found when it does not exist or was deleted
    /// </summary>
    Task<Result> UnpublishAsync(int reviewId, CancellationToken ctx = default);

    /// <summary>
    /// removes the review from the website for good, a Google review stays on Google
    /// </summary>
    Task<Result> DeleteAsync(int reviewId, CancellationToken ctx = default);

    /// <summary>
    /// the guest reviews their stay from the booking page, once it is over and fully paid, one review per booking
    /// the review stays hidden until an admin publishes it
    /// not found for a wrong link or email, conflict when the stay can't be reviewed (anymore)
    /// </summary>
    Task<Result<ReviewDto.Guest>> CreateGuestReviewAsync(ReviewRequest.GuestCreate request, CancellationToken ctx = default);
}
