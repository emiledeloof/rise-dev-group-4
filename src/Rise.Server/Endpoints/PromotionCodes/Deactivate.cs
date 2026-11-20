using Rise.Shared.Identity;
using Rise.Shared.PromotionCodes;

namespace Rise.Server.Endpoints.PromotionCodes;

public class Deactivate(IPromotionCodeService promotionCodeService) : EndpointWithoutRequest<Result>
{
    public override void Configure()
    {
        Post("/api/promotion-codes/{id:int}/deactivate");
        Roles(AppRoles.Administrator);
    }

    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => promotionCodeService.DeactivateAsync(Route<int>("id"), ct);
}

