using Rise.Shared.Identity;
using Rise.Shared.SocialLinks;

namespace Rise.Server.Endpoints.SocialLinks;

/// <summary>
/// adds a social media link, admin only
/// </summary>
public class Create(ISocialLinkService socialLinkService) : Endpoint<SocialLinkRequest.Create, Result<SocialLinkResponse.Create>>
{
    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        Post("/api/social-links");
        Policies(AppPolicies.AdministratorsOnly);
    }

    /// <summary>
    /// only called with a valid body, the validator already gave a 400 otherwise
    /// </summary>
    public override Task<Result<SocialLinkResponse.Create>> ExecuteAsync(SocialLinkRequest.Create req, CancellationToken ct)
        => socialLinkService.CreateAsync(req, ct);
}
