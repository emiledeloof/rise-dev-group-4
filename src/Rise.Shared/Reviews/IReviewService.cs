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
}
