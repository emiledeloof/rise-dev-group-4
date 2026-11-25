using Rise.Shared.Billing;
using Shouldly;

namespace Rise.Client.Billing;

/// <summary>
/// Tests for the validator of creating a Stripe payment link.
/// </summary>
public class PaymentLinkValidatorShould
{
    private readonly BillingRequest.CreatePaymentLink.Validator _validator = new();

    private static BillingRequest.CreatePaymentLink ValidRequest() => new()
    {
        BookingId = 7,
        Amount = 50m,
    };

    [Fact]
    public void AcceptAValidAmount()
    {
        _validator.Validate(ValidRequest()).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(100_000.01)]
    [InlineData(10.555)]
    public void RejectAnInvalidAmount(decimal amount)
    {
        var request = ValidRequest();
        request.Amount = amount;

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }
}
