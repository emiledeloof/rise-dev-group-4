using FastEndpoints;
using Rise.Shared.PromotionCodes;

namespace Rise.Server.Endpoints.PromotionCodes;

public class Validate(IPromotionCodeService promotionCodeService)
    : Endpoint<PromotionCodeRequest.Validate, Result<PromotionCodeResponse.Validate>>
{
    public override void Configure()
    {
        Post("/api/promotion-codes/validate");
        AllowAnonymous();
        Options(x => x.RequireRateLimiting("anonymous-write"));
    }

    public override Task<Result<PromotionCodeResponse.Validate>> ExecuteAsync(
        PromotionCodeRequest.Validate req,
        CancellationToken ct)
        => promotionCodeService.ValidateAsync(req, ct);
}
