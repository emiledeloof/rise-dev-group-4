using Microsoft.Extensions.Configuration;
using Stripe;
using Stripe.Checkout;

namespace Rise.Services.Payments;

/// <summary>
/// Stripe.NET implementation of the payment gateway.
/// </summary>
public sealed class StripePaymentGateway : IStripePaymentGateway
{
    private readonly StripeClient stripeClient;
    private readonly IConfiguration configuration;

    public StripePaymentGateway(IConfiguration configuration)
    {
        this.configuration = configuration;
        var secretKey = configuration["Stripe:SecretKey"];

        if (string.IsNullOrWhiteSpace(secretKey))
            throw new InvalidOperationException("Stripe:SecretKey is not configured.");

        stripeClient = new StripeClient(secretKey);
    }

    public async Task<StripeCheckoutSession> CreateCheckoutSessionAsync(
        StripeCheckoutSessionRequest request,
        CancellationToken cancellationToken = default)
    {
        var options = new SessionCreateOptions
        {
            Mode = "payment",
            SuccessUrl = request.SuccessUrl,
            CancelUrl = request.CancelUrl,
            CustomerEmail = request.CustomerEmail,
            Locale = request.Locale,
            Metadata = new Dictionary<string, string>
            {
                ["BookingId"] = request.BookingId,
                ["PaymentId"] = request.PaymentId,
                ["BookingNumber"] = request.BookingNumber
            },
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = request.Currency,
                        UnitAmount = decimal.ToInt64(request.Amount * 100m),
                        ProductData = new SessionLineItemPriceDataProductDataOptions
                        {
                            Name = $"Booking {request.BookingNumber}",
                            Description = "B&B booking"
                        }
                    }
                }
            ]
        };

        var service = stripeClient.V1.Checkout.Sessions;
        var session = await service.CreateAsync(options, cancellationToken: cancellationToken);

        if (string.IsNullOrWhiteSpace(session.Id) || string.IsNullOrWhiteSpace(session.Url))
            throw new InvalidOperationException("Stripe returned an incomplete Checkout Session.");

        return new StripeCheckoutSession(session.Id, session.Url);
    }

    public async Task<StripePaymentDetails?> GetPaymentDetailsAsync(
        string sessionId,
        CancellationToken cancellationToken = default)
    {
        var options = new SessionGetOptions
        {
            Expand = ["payment_intent.latest_charge"]
        };

        var service = stripeClient.V1.Checkout.Sessions;
        var session = await service.GetAsync(sessionId, options, cancellationToken: cancellationToken);

        var paymentIntent = session.PaymentIntent;
        if (paymentIntent is null)
            return null;

        var charge = paymentIntent.LatestCharge;
        var card = charge?.PaymentMethodDetails?.Card;

        return new StripePaymentDetails(
            paymentIntent.Id,
            charge?.ReceiptUrl,
            card?.Brand,
            card?.Last4,
            charge?.Created);
    }

    public async Task<bool> ExpireCheckoutSessionAsync(
        string sessionId,
        CancellationToken cancellationToken = default)
    {
        var service = stripeClient.V1.Checkout.Sessions;
        var session = await service.GetAsync(sessionId, cancellationToken: cancellationToken);

        // the guest paid in the last seconds, the webhook brings the payment in
        if (session.Status == "complete")
            return false;

        // "expired" already, eg after Stripe's own 24 h, nothing left to stop
        if (session.Status == "open")
            await service.ExpireAsync(sessionId, cancellationToken: cancellationToken);

        return true;
    }
}
