using Rise.Shared.ExtraServices;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.ExtraServices;

/// <summary>
/// Endpoint to activate an extra service.
/// </summary>
public class Activate(IExtraServiceService extraServiceService) : EndpointWithoutRequest<Result>
{
    public override void Configure()
    {
        Post("/api/extra-services/{id:int}/activate");
        Roles(AppRoles.Administrator);
    }

    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => extraServiceService.ActivateAsync(Route<int>("id"), ct);
}
