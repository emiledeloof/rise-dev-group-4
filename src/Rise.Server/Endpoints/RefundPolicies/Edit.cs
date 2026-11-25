using Rise.Shared.Identity;
using Rise.Shared.RefundPolicies;

namespace Rise.Server.Endpoints.RefundPolicies;

/// <summary>
/// changes a refund policy, the rates using it follow, admin only
/// </summary>
public class Edit(IRefundPolicyService refundPolicyService) : Endpoint<RefundPolicyRequest.Edit, Result>
{
    public override void Configure()
    {
        Put("/api/refund-policies");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(RefundPolicyRequest.Edit req, CancellationToken ct)
        => refundPolicyService.EditAsync(req, ct);
}
