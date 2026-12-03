using Rise.Shared.Identity;
using Rise.Shared.Media;

namespace Rise.Server.Endpoints.Media;

/// <summary>
/// removes an image that no room type or page shows anymore, admin only
/// </summary>
public class Delete(IMediaService mediaService) : EndpointWithoutRequest<Result>
{
    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        // ? verbs and routes instead of the delete helper, the class has the same name
        Verbs(Http.DELETE);
        Routes("/api/media/{mediaId:int}");
        Policies(AppPolicies.AdministratorsOnly);
    }

    /// <summary>
    /// hands the id of the url to the service
    /// </summary>
    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => mediaService.DeleteAsync(Route<int>("mediaId"), ct);
}
