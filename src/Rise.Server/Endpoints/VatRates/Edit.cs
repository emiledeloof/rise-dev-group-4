using Rise.Shared.Identity;
using Rise.Shared.VatRates;

namespace Rise.Server.Endpoints.VatRates;

/// <summary>
/// changes the name and pct of a VAT rate, admin only
/// </summary>
public class Edit(IVatRateService vatRateService) : Endpoint<VatRateRequest.Edit, Result>
{
    public override void Configure()
    {
        // same style as the amenity edit, the id is in the body
        Put("/api/vat-rates");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(VatRateRequest.Edit req, CancellationToken ct)
        => vatRateService.EditAsync(req, ct);
}
