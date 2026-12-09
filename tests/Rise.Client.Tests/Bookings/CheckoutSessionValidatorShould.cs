using Rise.Shared.Bookings;
using Shouldly;

namespace Rise.Client.Bookings;

/// <summary>
/// tests for <see cref="BookingRequest.CreateCheckoutSession.Validator"/>, the server refuses a payment without the link token and the email
/// </summary>
public class CheckoutSessionValidatorShould
{
    private const string Token = "0123456789abcdef0123456789abcdef";

    private readonly BookingRequest.CreateCheckoutSession.Validator _validator = new();

    [Fact]
    public void AcceptTheLinkTokenAndTheEmailOfABooking()
    {
        _validator.Validate(new BookingRequest.CreateCheckoutSession { AccessToken = Token, Email = "marie@example.com" })
            .IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("42")]
    [InlineData("0123456789abcdef0123456789abcdef0")]
    public void RejectAnythingElseThanAToken(string token)
    {
        _validator.Validate(new BookingRequest.CreateCheckoutSession { AccessToken = token, Email = "marie@example.com" })
            .IsValid.ShouldBeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not an email")]
    public void RejectAMissingOrWrongEmail(string email)
    {
        _validator.Validate(new BookingRequest.CreateCheckoutSession { AccessToken = Token, Email = email })
            .IsValid.ShouldBeFalse();
    }
}
