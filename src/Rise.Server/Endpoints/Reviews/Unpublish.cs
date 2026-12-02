using Rise.Shared.Identity;
using Rise.Shared.Reviews;

namespace Rise.Server.Endpoints.Reviews;

/// <summary>
/// hides a review from the website, admin only
/// </summary>
public class Unpublish(IReviewService reviewService) : EndpointWithoutRequest<Result>
{
    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        Post("/api/reviews/{reviewId:int}/unpublish");
        Policies(AppPolicies.AdministratorsOnly);
    }

    /// <summary>
    /// hands the id of the url to the service
    /// </summary>
    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => reviewService.UnpublishAsync(Route<int>("reviewId"), ct);
}
