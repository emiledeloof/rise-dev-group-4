using Rise.Shared.Identity;
using Rise.Shared.PromotionCodes;

namespace Rise.Server.Endpoints.PromotionCodes;

public class Edit(IPromotionCodeService promotionCodeService)
    : Endpoint<PromotionCodeRequest.Edit, Result>
{
    public override void Configure()
    {
        Put("/api/promotion-codes");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(
        PromotionCodeRequest.Edit req,
        CancellationToken ct)
        => promotionCodeService.EditAsync(req, ct);
}

