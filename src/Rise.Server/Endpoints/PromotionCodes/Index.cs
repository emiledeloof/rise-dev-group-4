using Rise.Shared.Identity;
using Rise.Shared.PromotionCodes;

namespace Rise.Server.Endpoints.PromotionCodes;

public class Index(IPromotionCodeService promotionCodeService)
    : EndpointWithoutRequest<Result<PromotionCodeResponse.Index>>
{
    public override void Configure()
    {
        Get("/api/promotion-codes");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<PromotionCodeResponse.Index>> ExecuteAsync(CancellationToken ct)
        => promotionCodeService.GetIndexAsync(ct);
}

