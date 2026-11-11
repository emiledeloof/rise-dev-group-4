using Rise.Shared.ExtraServices;

namespace Rise.Server.Endpoints.ExtraServices;

/// <summary>
/// Endpoint for guests in the booking flow, the active extra services with their price incl. VAT.
/// </summary>
public class Available(IExtraServiceService extraServiceService) : EndpointWithoutRequest<Result<ExtraServiceResponse.Index>>
{
    public override void Configure()
    {
        Get("/api/extra-services/available");
        AllowAnonymous();
    }

    public override Task<Result<ExtraServiceResponse.Index>> ExecuteAsync(CancellationToken ct)
        => extraServiceService.GetAvailableAsync(ct);
}
