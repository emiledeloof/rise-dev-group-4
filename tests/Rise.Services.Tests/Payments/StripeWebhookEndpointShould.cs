using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Ardalis.Result;
using FastEndpoints;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Rise.Server.Endpoints.Payments;
using Rise.Services.Payments;

namespace Rise.Services.Tests.Payments;

/// <summary>
/// tests for the <see cref="StripeWebhook"/> endpoint, the door stripe uses to tell a booking is paid
/// ! anyone can call this url, only the signature proves the call comes from stripe
/// </summary>
public class StripeWebhookEndpointShould
{
    private const string Secret = "whsec_test_secret";

    private readonly IStripeWebhookService _webhookService = Substitute.For<IStripeWebhookService>();

    public StripeWebhookEndpointShould()
    {
        _webhookService
            .HandleCheckoutSessionCompletedAsync(Arg.Any<StripeCheckoutSessionCompleted>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
    }

    /// <summary>
    /// a paid checkout session is passed to the service with its session id and payment id
    /// </summary>
    [Theory]
    [InlineData("checkout.session.completed")]
    [InlineData("checkout.session.async_payment_succeeded")]
    public async Task PassAPaidSessionToTheService(string eventType)
    {
        var payload = EventJson(eventType);

        var result = await SendAsync(payload, Sign(payload, Secret));

        result.IsSuccess.ShouldBeTrue();
        await _webhookService.Received(1).HandleCheckoutSessionCompletedAsync(
            Arg.Is<StripeCheckoutSessionCompleted>(x => x.SessionId == "cs_test_1" && x.PaymentId == 42),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// a call without the stripe signature header is refused before reading anything
    /// </summary>
    [Fact]
    public async Task RefuseACallWithoutSignature()
    {
        var result = await SendAsync(EventJson(), signature: null);

        result.Status.ShouldBe(ResultStatus.Invalid);
        await ShouldNotReachTheServiceAsync();
    }

    /// <summary>
    /// ! someone who does not know the secret cannot mark a booking as paid
    /// </summary>
    [Fact]
    public async Task RefuseAnEventSignedWithAnotherSecret()
    {
        var payload = EventJson();

        var result = await SendAsync(payload, Sign(payload, "whsec_fake_secret"));

        result.Status.ShouldBe(ResultStatus.Invalid);
        await ShouldNotReachTheServiceAsync();
    }

    /// <summary>
    /// a signed event changed afterwards, eg another payment id, does not match its signature anymore
    /// </summary>
    [Fact]
    public async Task RefuseAnEventChangedAfterItWasSigned()
    {
        var signature = Sign(EventJson(paymentId: "42"), Secret);

        var result = await SendAsync(EventJson(paymentId: "43"), signature);

        result.Status.ShouldBe(ResultStatus.Invalid);
        await ShouldNotReachTheServiceAsync();
    }

    /// <summary>
    /// an old event sent again, eg replayed by an attacker, is refused after the 5 min tolerance of stripe
    /// </summary>
    [Fact]
    public async Task RefuseAnOldEventSentAgain()
    {
        var payload = EventJson();

        var result = await SendAsync(payload, Sign(payload, Secret, DateTimeOffset.UtcNow.AddMinutes(-10)));

        result.Status.ShouldBe(ResultStatus.Invalid);
        await ShouldNotReachTheServiceAsync();
    }

    /// <summary>
    /// other stripe events are answered with success so stripe stops sending them, but nothing changes
    /// </summary>
    [Fact]
    public async Task IgnoreOtherEventTypes()
    {
        var payload = EventJson(eventType: "checkout.session.expired");

        var result = await SendAsync(payload, Sign(payload, Secret));

        result.IsSuccess.ShouldBeTrue();
        await ShouldNotReachTheServiceAsync();
    }

    /// <summary>
    /// a session that is not paid yet, eg a bank transfer still running, does not confirm the booking
    /// </summary>
    [Fact]
    public async Task NotConfirmASessionThatIsNotPaid()
    {
        var payload = EventJson(paymentStatus: "unpaid");

        var result = await SendAsync(payload, Sign(payload, Secret));

        result.IsSuccess.ShouldBeTrue();
        await ShouldNotReachTheServiceAsync();
    }

    /// <summary>
    /// without a valid payment id the endpoint cannot know which booking is paid
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("abc")]
    public async Task RefuseASessionWithoutAValidPaymentId(string? paymentId)
    {
        var payload = EventJson(paymentId: paymentId);

        var result = await SendAsync(payload, Sign(payload, Secret));

        result.Status.ShouldBe(ResultStatus.Invalid);
        await ShouldNotReachTheServiceAsync();
    }

    /// <summary>
    /// a server without webhook secret is a setup error, it fails loudly instead of accepting every call
    /// </summary>
    [Fact]
    public async Task FailWhenTheSecretIsNotConfigured()
    {
        var payload = EventJson();

        await Should.ThrowAsync<InvalidOperationException>(() => SendAsync(payload, Sign(payload, Secret), secret: null));
    }

    // runs the endpoint like a real http call with the given body and header
    private async Task<Result> SendAsync(string payload, string? signature, string? secret = Secret)
    {
        var configuration = Substitute.For<IConfiguration>();
        configuration["Stripe:WebhookSecret"].Returns(secret);

        var endpoint = Factory.Create<StripeWebhook>(
            context =>
            {
                context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(payload));
                if (signature is not null)
                    context.Request.Headers["Stripe-Signature"] = signature;
            },
            configuration,
            _webhookService,
            Substitute.For<ILogger<StripeWebhook>>());

        return await endpoint.ExecuteAsync(CancellationToken.None);
    }

    private async Task ShouldNotReachTheServiceAsync()
        => await _webhookService.DidNotReceive().HandleCheckoutSessionCompletedAsync(
            Arg.Any<StripeCheckoutSessionCompleted>(),
            Arg.Any<CancellationToken>());

    // same signature as stripe sends, t is the time and v1 the hmac of "time.payload" with the secret
    private static string Sign(string payload, string secret, DateTimeOffset? signedAt = null)
    {
        var timestamp = (signedAt ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{payload}"));

        return $"t={timestamp},v1={Convert.ToHexStringLower(hash)}";
    }

    // smallest stripe event json with a checkout session inside
    private static string EventJson(
        string eventType = "checkout.session.completed",
        string paymentStatus = "paid",
        string? paymentId = "42")
    {
        var metadata = paymentId is null ? "{}" : $$"""{"PaymentId":"{{paymentId}}"}""";

        return $$"""
            {
              "id": "evt_test_1",
              "object": "event",
              "api_version": "2025-01-27.acacia",
              "created": 1763550000,
              "type": "{{eventType}}",
              "data": {
                "object": {
                  "id": "cs_test_1",
                  "object": "checkout.session",
                  "created": 1763550000,
                  "payment_status": "{{paymentStatus}}",
                  "metadata": {{metadata}}
                }
              }
            }
            """;
    }
}
