using Rise.Shared.Identity;
using Rise.Shared.SocialLinks;

namespace Rise.Server.Endpoints.SocialLinks;

/// <summary>
/// changes the name, link and logo of a social media link, admin only
/// </summary>
public class Edit(ISocialLinkService socialLinkService) : Endpoint<SocialLinkRequest.Edit, Result>
{
    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        // same style as the amenity edit, the id is in the body
        Put("/api/social-links");
        Policies(AppPolicies.AdministratorsOnly);
    }

    /// <summary>
    /// only called with a valid body, the validator already gave a 400 otherwise
    /// </summary>
    public override Task<Result> ExecuteAsync(SocialLinkRequest.Edit req, CancellationToken ct)
        => socialLinkService.EditAsync(req, ct);
}
