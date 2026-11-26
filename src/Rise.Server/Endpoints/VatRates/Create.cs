using Rise.Shared.Identity;
using Rise.Shared.VatRates;

namespace Rise.Server.Endpoints.VatRates;

/// <summary>
/// adds a VAT rate, admin only
/// </summary>
public class Create(IVatRateService vatRateService) : Endpoint<VatRateRequest.Create, Result<VatRateResponse.Create>>
{
    public override void Configure()
    {
        Post("/api/vat-rates");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<VatRateResponse.Create>> ExecuteAsync(VatRateRequest.Create req, CancellationToken ct)
        => vatRateService.CreateAsync(req, ct);
}
