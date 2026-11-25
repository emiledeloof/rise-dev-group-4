using Rise.Shared.Identity;
using Rise.Shared.RefundPolicies;

namespace Rise.Server.Endpoints.RefundPolicies;

/// <summary>
/// deletes a refund policy that no rate uses, admin only
/// </summary>
public class Delete(IRefundPolicyService refundPolicyService) : EndpointWithoutRequest<Result>
{
    public override void Configure()
    {
        // ? verbs and routes instead of the delete helper, the class has the same name
        Verbs(Http.DELETE);
        Routes("/api/refund-policies/{refundPolicyId:int}");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => refundPolicyService.DeleteAsync(Route<int>("refundPolicyId"), ct);
}
