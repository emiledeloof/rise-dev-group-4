using Rise.Shared.Guests;

namespace Rise.Server.Endpoints.Guests;

/// <summary>
/// public, checkout asks if the email may pay on site, POST so the email stays out of the url and the logs
/// ! it tells whether an email is an allowed guest, the story needs that, the answer is only a yes or no
/// </summary>
public sealed class OnSitePaymentEligibility(IGuestService guestService)
    : Endpoint<GuestRequest.OnSitePaymentEligibility, Result<GuestResponse.OnSitePaymentEligibility>>
{
    public override void Configure()
    {
        Post("/api/guests/on-site-payment-eligibility");
        AllowAnonymous();
        // ! slows down guessing which emails may pay on site
        Options(x => x.RequireRateLimiting("anonymous-write"));
    }

    public override Task<Result<GuestResponse.OnSitePaymentEligibility>> ExecuteAsync(
        GuestRequest.OnSitePaymentEligibility req, CancellationToken ct)
        => guestService.GetOnSitePaymentEligibilityAsync(req, ct);
}
