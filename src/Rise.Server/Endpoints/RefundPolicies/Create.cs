using Rise.Shared.Identity;
using Rise.Shared.RefundPolicies;

namespace Rise.Server.Endpoints.RefundPolicies;

/// <summary>
/// creates a refund policy, admin only
/// </summary>
public class Create(IRefundPolicyService refundPolicyService)
    : Endpoint<RefundPolicyRequest.Create, Result<RefundPolicyResponse.Create>>
{
    public override void Configure()
    {
        Post("/api/refund-policies");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<RefundPolicyResponse.Create>> ExecuteAsync(RefundPolicyRequest.Create req, CancellationToken ct)
        => refundPolicyService.CreateAsync(req, ct);
}
