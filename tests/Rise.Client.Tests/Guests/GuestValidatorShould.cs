using Rise.Shared.Guests;
using Shouldly;

namespace Rise.Client.Guests;

/// <summary>
/// tests for the phone rules of <see cref="GuestRequest.Create.Validator"/>, shared by the guest form and the api
/// </summary>
public class GuestValidatorShould
{
    private static GuestRequest.Create ValidGuest(string phone) => new()
    {
        FirstName = "Marie",
        LastName = "Peeters",
        Email = "marie@example.com",
        PhoneNumber = phone,
        AddressLine1 = "Stationsstraat 5",
        Country = "Belgium",
    };

    private static IEnumerable<string> PhoneErrorsOf(string phone) =>
        new GuestRequest.Create.Validator().Validate(ValidGuest(phone)).Errors
            .Where(e => e.PropertyName == nameof(GuestRequest.Create.PhoneNumber))
            .Select(e => e.ErrorMessage);

    [Theory]
    [InlineData("+32 470 12 34 56")]
    [InlineData("+33 6 12 34 56 78")]
    [InlineData("+352 621 123")]
    [InlineData("+44 (0)20 7946 0958")]
    [InlineData("+49-30-1234567")]
    [InlineData("+380 44 123 4567")]
    public void AcceptAValidPhoneNumber(string phone)
    {
        PhoneErrorsOf(phone).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("+32 470")]
    [InlineData("+3247")]
    public void RejectAPhoneNumberWithTooFewDigits(string phone)
    {
        PhoneErrorsOf(phone).ShouldContain("A phone number has 7 to 15 digits, country code included.");
    }

    [Fact]
    public void RejectAPhoneNumberWithTooManyDigits()
    {
        // 16 digits, one more than the international maximum
        PhoneErrorsOf("+32 470 12 34 56 78 90 12").ShouldContain("A phone number has 7 to 15 digits, country code included.");
    }

    [Theory]
    [InlineData("+32 470 12 34 5a")]
    [InlineData("32+470123456")]
    [InlineData("call me +32470123456")]
    public void RejectLettersOrAPlusInTheMiddle(string phone)
    {
        PhoneErrorsOf(phone).ShouldContain("A phone number can only contain digits, spaces and + - . ( ).");
    }

    [Theory]
    [InlineData("0470 12 34 56")]
    [InlineData("470123456")]
    public void RejectANumberWithoutItsCountryCode(string phone)
    {
        // eg "Other" picked in the form and the number typed without +
        PhoneErrorsOf(phone).ShouldBe([GuestRequest.Create.Validator.CountryCodeMissing]);
    }

    [Fact]
    public void GiveOneMessageAtATime()
    {
        // no code and too few digits, the guest first adds the code
        PhoneErrorsOf("12345").ShouldBe([GuestRequest.Create.Validator.CountryCodeMissing]);
    }

    [Fact]
    public void OnlySayItIsRequiredWhenEmpty()
    {
        PhoneErrorsOf("").ShouldBe(["Phone number is required."]);
    }
}
