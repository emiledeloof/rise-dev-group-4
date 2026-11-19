using Rise.Services.Bookings;
using Shouldly;

namespace Rise.Services.Tests.Bookings;

public class BookingLinkSignerShould
{
    private const string Key = "rise-test-signing-key-of-at-least-32-chars";

    private readonly BookingLinkSigner _signer = new(Key);

    [Fact]
    public void SignABookingNumberAlwaysTheSameWay()
    {
        var signature = _signer.Sign("20261001-SVM-000001");

        signature.ShouldMatch("^[0-9a-f]{32}$");
        new BookingLinkSigner(Key).Sign("20261001-SVM-000001").ShouldBe(signature);
    }

    [Fact]
    public void AcceptOnlyTheSignatureOfThatBookingNumber()
    {
        var signature = _signer.Sign("20261001-SVM-000001");

        _signer.IsValid("20261001-SVM-000001", signature.ToUpperInvariant()).ShouldBeTrue();
        _signer.IsValid("20261001-SVM-000002", signature).ShouldBeFalse();
        _signer.IsValid("20261001-SVM-000001", "0123456789abcdef0123456789abcdef").ShouldBeFalse();
        _signer.IsValid("20261001-SVM-000001", "short").ShouldBeFalse();
    }

    [Fact]
    public void SignDifferentlyWithAnotherKey()
    {
        var other = new BookingLinkSigner("another-test-signing-key-of-32-chars-or-more");

        other.Sign("20261001-SVM-000001").ShouldNotBe(_signer.Sign("20261001-SVM-000001"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("too-short")]
    public void RefuseAMissingOrShortKey(string? key)
    {
        Should.Throw<InvalidOperationException>(() => new BookingLinkSigner(key));
    }
}
