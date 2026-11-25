using Rise.Shared.Identity;
using Rise.Shared.VatRates;

namespace Rise.Server.Endpoints.VatRates;

/// <summary>
/// all VAT rates, for the settings page and the VAT selects of the admin pages
/// </summary>
public class Index(IVatRateService vatRateService) : EndpointWithoutRequest<Result<VatRateResponse.Index>>
{
    public override void Configure()
    {
        Get("/api/vat-rates");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<VatRateResponse.Index>> ExecuteAsync(CancellationToken ct)
        => vatRateService.GetIndexAsync(ct);
}
