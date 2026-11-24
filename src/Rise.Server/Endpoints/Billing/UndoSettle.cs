using Rise.Shared.Billing;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Billing;

/// <summary>reopens a settled bill so a mistake can be corrected, returns the open bill</summary>
public sealed class UndoSettle(IBillingService billingService)
    : Endpoint<BillingRequest.UndoSettlement, Result<BillingDto.Bill>>
{
    public override void Configure()
    {
        Post("/api/bookings/{BookingId}/bill/settle/undo");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<BillingDto.Bill>> ExecuteAsync(BillingRequest.UndoSettlement req, CancellationToken ct)
    {
        return billingService.UndoSettlementAsync(req, ct);
    }
}
