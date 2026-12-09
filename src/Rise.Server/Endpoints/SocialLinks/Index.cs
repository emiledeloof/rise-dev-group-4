using Rise.Shared.SocialLinks;

namespace Rise.Server.Endpoints.SocialLinks;

/// <summary>
/// every social media link, public: the footer of the site shows them to every guest
/// </summary>
public class Index(ISocialLinkService socialLinkService) : EndpointWithoutRequest<Result<SocialLinkResponse.Index>>
{
    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        Get("/api/social-links");
        AllowAnonymous();
    }

    /// <summary>
    /// asks the service for the list
    /// </summary>
    public override Task<Result<SocialLinkResponse.Index>> ExecuteAsync(CancellationToken ct)
        => socialLinkService.GetIndexAsync(ct);
}
