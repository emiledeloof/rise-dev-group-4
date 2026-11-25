using Rise.Shared.RefundPolicies;
using Shouldly;

namespace Rise.Client.RefundPolicies;

/// <summary>
/// rules of the policy form, the same validator runs on the server
/// </summary>
public class RefundPolicyValidatorShould
{
    private readonly RefundPolicyRequest.Create.Validator _createValidator = new();
    private readonly RefundPolicyRequest.Edit.Validator _editValidator = new();

    // the client rules, 100% up to 30 days, 50% up to 7 days
    private static RefundPolicyRequest.Create ValidRequest() => new() { Name = "Flexible" };

    [Fact]
    public void AcceptTheDefaultRules()
    {
        _createValidator.Validate(ValidRequest()).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectAnEmptyName(string name)
    {
        var request = ValidRequest();
        request.Name = name;

        _createValidator.Validate(request).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RejectATooLongName()
    {
        var request = ValidRequest();
        request.Name = new string('x', 101);

        _createValidator.Validate(request).IsValid.ShouldBeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void AcceptAPartialRefundOfZeroOrHundred(int percent)
    {
        var request = ValidRequest();
        request.PartialRefundPercent = percent;

        _createValidator.Validate(request).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void RejectAPartialRefundOutsideZeroToHundred(int percent)
    {
        var request = ValidRequest();
        request.PartialRefundPercent = percent;

        _createValidator.Validate(request).IsValid.ShouldBeFalse();
    }

    /// <summary>
    /// the full refund period must be strictly longer than the partial one
    /// </summary>
    [Theory]
    [InlineData(7, 7)]
    [InlineData(5, 7)]
    public void RejectAFullPeriodNotLongerThanThePartialOne(int fullDays, int partialDays)
    {
        var request = ValidRequest();
        request.FullRefundDays = fullDays;
        request.PartialRefundDays = partialDays;

        _createValidator.Validate(request).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RejectNegativePartialDays()
    {
        var request = ValidRequest();
        request.PartialRefundDays = -1;

        _createValidator.Validate(request).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RejectAnEditWithoutAPolicyId()
    {
        _editValidator.Validate(new RefundPolicyRequest.Edit { Name = "Flexible" }).IsValid.ShouldBeFalse();
        _editValidator.Validate(new RefundPolicyRequest.Edit { Id = 1, Name = "Flexible" }).IsValid.ShouldBeTrue();
    }
}
