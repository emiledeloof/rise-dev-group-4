using Rise.Shared.Reviews;

namespace Rise.Server.Endpoints.Reviews;

/// <summary>
/// one page of the published reviews, called by the landing page and the reviews page
/// </summary>
/// <param name="reviewService">reads the reviews from the db</param>
public class List(IReviewService reviewService) : Endpoint<ReviewRequest.List, Result<ReviewResponse.List>>
{
    /// <summary>
    /// url, http verb and who can call it
    /// </summary>
    public override void Configure()
    {
        // GET because we only read, the page comes in the url eg ?skip=0&take=3
        Get("/api/reviews");

        // any visitor can read the reviews, no login needed
        AllowAnonymous();
    }

    /// <summary>
    /// runs after the List validator said skip and take are ok
    /// </summary>
    public override Task<Result<ReviewResponse.List>> ExecuteAsync(ReviewRequest.List req, CancellationToken ct)
    {
        return reviewService.GetListAsync(req, ct);
    }
}
