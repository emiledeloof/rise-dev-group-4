using Rise.Shared.ExtraServices;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.ExtraServices;

/// <summary>
/// Endpoint to deactivate an extra service.
/// </summary>
public class Deactivate(IExtraServiceService extraServiceService) : EndpointWithoutRequest<Result>
{
    public override void Configure()
    {
        Post("/api/extra-services/{id:int}/deactivate");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => extraServiceService.DeactivateAsync(Route<int>("id"), ct);
}
