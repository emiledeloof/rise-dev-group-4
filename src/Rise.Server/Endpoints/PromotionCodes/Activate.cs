using Rise.Shared.Identity;
using Rise.Shared.PromotionCodes;

namespace Rise.Server.Endpoints.PromotionCodes;

public class Activate(IPromotionCodeService promotionCodeService) : EndpointWithoutRequest<Result>
{
    public override void Configure()
    {
        Post("/api/promotion-codes/{id:int}/activate");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => promotionCodeService.ActivateAsync(Route<int>("id"), ct);
}

