using Rise.Shared.Identity;
using Rise.Shared.SocialLinks;

namespace Rise.Server.Endpoints.SocialLinks;

/// <summary>
/// removes a social media link from the footer, admin only
/// </summary>
public class Delete(ISocialLinkService socialLinkService) : EndpointWithoutRequest<Result>
{
    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        // ? verbs and routes instead of the delete helper, the class has the same name
        Verbs(Http.DELETE);
        Routes("/api/social-links/{socialLinkId:int}");
        Policies(AppPolicies.AdministratorsOnly);
    }

    /// <summary>
    /// hands the id of the url to the service
    /// </summary>
    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => socialLinkService.DeleteAsync(Route<int>("socialLinkId"), ct);
}
