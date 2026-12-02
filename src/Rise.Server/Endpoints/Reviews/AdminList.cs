using Rise.Shared.Identity;
using Rise.Shared.Reviews;

namespace Rise.Server.Endpoints.Reviews;

/// <summary>
/// one page of all the reviews, shown and hidden, for the admin reviews page
/// </summary>
/// <param name="reviewService">reads the reviews from the db</param>
public class AdminList(IReviewService reviewService) : Endpoint<ReviewRequest.AdminList, Result<ReviewResponse.AdminList>>
{
    /// <summary>
    /// url, http verb and who can call it
    /// </summary>
    public override void Configure()
    {
        // the page comes in the url eg ?skip=0&take=20, shown and hidden reviews in one list
        Get("/api/admin/reviews");
        Policies(AppPolicies.AdministratorsOnly);
    }

    /// <summary>
    /// runs after the AdminList validator said the request is ok
    /// </summary>
    public override Task<Result<ReviewResponse.AdminList>> ExecuteAsync(ReviewRequest.AdminList req, CancellationToken ct)
        => reviewService.GetAdminListAsync(req, ct);
}
