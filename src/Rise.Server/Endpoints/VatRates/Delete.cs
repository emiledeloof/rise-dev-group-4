using Rise.Shared.Identity;
using Rise.Shared.VatRates;

namespace Rise.Server.Endpoints.VatRates;

/// <summary>
/// deletes a VAT rate that nothing uses anymore, admin only
/// </summary>
public class Delete(IVatRateService vatRateService) : EndpointWithoutRequest<Result>
{
    public override void Configure()
    {
        // ? verbs and routes instead of the delete helper, the class has the same name
        Verbs(Http.DELETE);
        Routes("/api/vat-rates/{vatRateId:int}");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(CancellationToken ct)
        => vatRateService.DeleteAsync(Route<int>("vatRateId"), ct);
}
