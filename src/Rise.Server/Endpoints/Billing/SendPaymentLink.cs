using Rise.Shared.Billing;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Billing;

/// <summary>
/// E-mails the link of an open Stripe payment to the guest, the link is then valid for 15 minutes.
/// </summary>
public sealed class SendPaymentLink(IBillingService billingService)
    : Endpoint<BillingRequest.SendPaymentLink, Result<BillingDto.Bill>>
{
    public override void Configure()
    {
        Post("/api/bookings/{BookingId}/bill/payments/{PaymentId}/send-link");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<BillingDto.Bill>> ExecuteAsync(BillingRequest.SendPaymentLink req, CancellationToken ct)
    {
        return billingService.SendPaymentLinkAsync(req, ct);
    }
}
