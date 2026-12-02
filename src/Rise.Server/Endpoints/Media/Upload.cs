using Rise.Shared.Identity;
using Rise.Shared.Media;

namespace Rise.Server.Endpoints.Media;

/// <summary>
/// stores an image picked by the admin on their computer, admin only
/// </summary>
public class Upload(IMediaService mediaService) : Endpoint<MediaRequest.Upload, Result<MediaResponse.Upload>>
{
    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        Post("/api/media");
        Policies(AppPolicies.AdministratorsOnly);
    }

    /// <summary>
    /// only called with a valid body, the validator already refused a file that is not an image
    /// </summary>
    public override Task<Result<MediaResponse.Upload>> ExecuteAsync(MediaRequest.Upload req, CancellationToken ct)
        => mediaService.UploadAsync(req, ct);
}
