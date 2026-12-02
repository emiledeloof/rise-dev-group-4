using Rise.Shared.Guests;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Guests;

/// <summary>
/// the admin allows or forbids a guest to pay on site, admins only
/// </summary>
public sealed class SetOnSitePayment(IGuestService guestService) : Endpoint<GuestRequest.SetOnSitePayment, Result>
{
    public override void Configure()
    {
        Put("/api/guests/{GuestId}/on-site-payment");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(GuestRequest.SetOnSitePayment req, CancellationToken ct)
        => guestService.SetOnSitePaymentAsync(req, ct);
}
