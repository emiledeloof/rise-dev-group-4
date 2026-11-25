using Rise.Shared.Identity;
using Rise.Shared.RefundPolicies;

namespace Rise.Server.Endpoints.RefundPolicies;

/// <summary>
/// every refund policy with the nb of rates using it, admin only
/// </summary>
public class Index(IRefundPolicyService refundPolicyService) : EndpointWithoutRequest<Result<RefundPolicyResponse.Index>>
{
    public override void Configure()
    {
        Get("/api/refund-policies");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<RefundPolicyResponse.Index>> ExecuteAsync(CancellationToken ct)
        => refundPolicyService.GetIndexAsync(ct);
}
