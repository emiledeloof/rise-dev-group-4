using Rise.Shared.Billing;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Billing;

/// <summary>
/// Creates a Stripe payment link for an additional amount on a booking, eg for an added service.
/// </summary>
public sealed class CreatePaymentLink(IBillingService billingService)
    : Endpoint<BillingRequest.CreatePaymentLink, Result<BillingDto.PaymentLinkResult>>
{
    public override void Configure()
    {
        Post("/api/bookings/{BookingId}/bill/payment-link");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<BillingDto.PaymentLinkResult>> ExecuteAsync(BillingRequest.CreatePaymentLink req, CancellationToken ct)
    {
        return billingService.CreatePaymentLinkAsync(req, ct);
    }
}
