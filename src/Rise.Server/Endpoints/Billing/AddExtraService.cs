using Rise.Shared.Billing;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Billing;

/// <summary>
/// Adds an extra service of the catalogue to the bill, eg breakfast, returns the whole bill with the new totals.
/// </summary>
public sealed class AddExtraService(IBillingService billingService)
    : Endpoint<BillingRequest.AddExtraService, Result<BillingDto.Bill>>
{
    public override void Configure()
    {
        Post("/api/bookings/{BookingId}/bill/extra-services");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<BillingDto.Bill>> ExecuteAsync(BillingRequest.AddExtraService req, CancellationToken ct)
    {
        return billingService.AddExtraServiceAsync(req, ct);
    }
}
