using Rise.Shared.Identity;
using Rise.Shared.Media;

namespace Rise.Server.Endpoints.Media;

/// <summary>
/// all images of the media library, admin only
/// </summary>
public class Index(IMediaService mediaService) : EndpointWithoutRequest<Result<MediaResponse.Index>>
{
    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        Get("/api/media");
        Policies(AppPolicies.AdministratorsOnly);
    }

    /// <summary>
    /// asks the service for the list
    /// </summary>
    public override Task<Result<MediaResponse.Index>> ExecuteAsync(CancellationToken ct)
        => mediaService.GetIndexAsync(ct);
}
