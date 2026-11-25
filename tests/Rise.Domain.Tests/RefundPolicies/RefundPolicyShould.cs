using Rise.Domain.Rooms;

namespace Rise.Domain.Tests.RefundPolicies;

public class RefundPolicyShould
{
    [Fact]
    public void KeepItsTrimmedNameAndRules()
    {
        var policy = new RefundPolicy("  Flexible  ", 30, 7, 50);

        policy.Name.ShouldBe("Flexible");
        policy.FullRefundDays.ShouldBe(30);
        policy.PartialRefundDays.ShouldBe(7);
        policy.PartialRefundPercent.ShouldBe(50);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectAnEmptyName(string? name)
    {
        Should.Throw<ArgumentException>(() => new RefundPolicy(name!, 30, 7, 50));
    }

    [Fact]
    public void RejectATooLongName()
    {
        Should.Throw<ArgumentException>(() => new RefundPolicy(new string('x', RefundPolicy.NameMaxLength + 1), 30, 7, 50));
    }

    [Fact]
    public void RejectNegativeRefundDays()
    {
        Should.Throw<ArgumentException>(() => new RefundPolicy("Flexible", 30, -1, 50));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void RejectAPartialRefundOutsideZeroToHundred(int percent)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new RefundPolicy("Flexible", 30, 7, percent));
    }

    /// <summary>
    /// eg 100 pct up to 30 days and 50 pct up to 40 days makes no sense for the guest
    /// </summary>
    [Theory]
    [InlineData(30, 40)]
    [InlineData(7, 7)]
    public void RejectAPartialRefundPeriodNotShorterThanTheFullOne(int fullDays, int partialDays)
    {
        Should.Throw<ArgumentException>(() => new RefundPolicy("Flexible", fullDays, partialDays, 50));
    }

    [Fact]
    public void ChangeItsRulesWhenUpdated()
    {
        var policy = new RefundPolicy("Flexible", 30, 7, 50);

        policy.Update("Semi flexible", 14, 3, 25);

        policy.Name.ShouldBe("Semi flexible");
        policy.FullRefundDays.ShouldBe(14);
        policy.PartialRefundDays.ShouldBe(3);
        policy.PartialRefundPercent.ShouldBe(25);
    }

    [Fact]
    public void KeepItsRulesWhenAnUpdateIsRefused()
    {
        var policy = new RefundPolicy("Flexible", 30, 7, 50);

        Should.Throw<ArgumentException>(() => policy.Update("Broken", 5, 10, 50));

        policy.Name.ShouldBe("Flexible");
        policy.FullRefundDays.ShouldBe(30);
    }
}
