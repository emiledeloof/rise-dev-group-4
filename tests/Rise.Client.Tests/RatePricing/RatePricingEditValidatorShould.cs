using Rise.Shared.RatePricing;
using Shouldly;

namespace Rise.Client.RatePricing;

/// <summary>
/// tests for <see cref="RatePricingRequest.Edit.Validator"/>, same rules on the client and on the server
/// same idea as Bookings/BookingCreateValidatorShould.cs
/// </summary>
public class RatePricingEditValidatorShould
{
    private readonly RatePricingRequest.Edit.Validator _validator = new();

    // a valid request, each test breaks one rule
    private static RatePricingRequest.Edit ValidRequest() => new() { RateId = 1, PricePerNight = 175m, MinNights = 1 };

    /// <summary>
    /// a normal price passes
    /// </summary>
    [Fact]
    public void AcceptAValidPrice()
    {
        _validator.Validate(ValidRequest()).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void RejectAnEndDateBeforeTheStartDate()
    {
        var request = ValidRequest();
        request.StartDate = new DateOnly(2026, 10, 31);
        request.EndDate = new DateOnly(2026, 10, 1);

        var result = _validator.Validate(request);

        result.IsValid.ShouldBeFalse();
        result.Errors.Select(error => error.ErrorMessage)
            .ShouldContain("Start date must be before end date.");
    }

    /// <summary>
    /// the lowest price that still passes, 1 cent
    /// </summary>
    [Fact]
    public void AcceptOneCent()
    {
        var request = ValidRequest();
        request.PricePerNight = 0.01m;

        _validator.Validate(request).IsValid.ShouldBeTrue();
    }

    /// <summary>
    /// 0 and negative prices are refused, Theory runs the test once per InlineData line
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void RejectAPriceOfZeroOrLess(decimal price)
    {
        var request = ValidRequest();
        request.PricePerNight = price;

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    /// <summary>
    /// the db keeps 2 decimals, a 3rd one would be lost
    /// </summary>
    [Fact]
    public void RejectMoreThanTwoDecimals()
    {
        var request = ValidRequest();
        request.PricePerNight = 175.123m;

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    /// <summary>
    /// no rate chosen, id 0 is never a real rate
    /// </summary>
    [Fact]
    public void RejectAMissingRate()
    {
        var request = ValidRequest();
        request.RateId = 0;

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    /// <summary>
    /// a stay is at least 1 night, 0 and negative are refused
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RejectMinNightsOfZeroOrLess(int minNights)
    {
        var request = ValidRequest();
        request.MinNights = minNights;

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    // a valid refundable request, with a policy of the policies page
    private static RatePricingRequest.Edit ValidRefundableRequest() => new()
    {
        RateId = 1,
        PricePerNight = 175m,
        MinNights = 1,
        IsRefundable = true,
        RefundPolicyId = 3,
    };

    [Fact]
    public void AcceptARefundableRateWithAPolicy()
    {
        _validator.Validate(ValidRefundableRequest()).IsValid.ShouldBeTrue();
    }

    /// <summary>
    /// the refund rules live in the policy, a refundable rate without one would refund nothing
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public void RejectARefundableRateWithoutAPolicy(int? refundPolicyId)
    {
        var request = ValidRefundableRequest();
        request.RefundPolicyId = refundPolicyId;

        var result = _validator.Validate(request);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RatePricingRequest.Edit.RefundPolicyId));
    }

    [Fact]
    public void NotNeedAPolicyForANonRefundableRate()
    {
        var request = ValidRequest();
        request.IsRefundable = false;
        request.RefundPolicyId = null;

        _validator.Validate(request).IsValid.ShouldBeTrue();
    }
}
