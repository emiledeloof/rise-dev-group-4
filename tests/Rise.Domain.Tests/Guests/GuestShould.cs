using Rise.Domain.Guests;

namespace Rise.Domain.Tests.Guests;

public class GuestShould
{
    private static GuestAddress ValidAddress => new("Koningstraat 12", null, "Belgium");

    [Fact]
    public void BeCreated()
    {
        var guest = new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", ValidAddress);

        guest.Name.ShouldBe("Jan Janssens");
        guest.Email.ShouldBe("jan@example.com");
        guest.Address.ShouldBe(ValidAddress);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("")]
    public void NotBeCreatedWithAnInvalidName(string? name)
    {
        Action act = () => new Guest(name!, "jan@example.com", "+32 470 12 34 56", ValidAddress);

        act.ShouldThrow<ArgumentException>();
    }

    /// <summary>
    /// one email is one guest whatever the guest typed, see <see cref="Guest.NormalizeEmail"/>
    /// </summary>
    [Theory]
    [InlineData("Jan@Example.com")]
    [InlineData("JAN@EXAMPLE.COM")]
    [InlineData("  jan@example.com  ")]
    public void StoreTheEmailTrimmedAndInLowerCase(string email)
    {
        var guest = new Guest("Jan Janssens", email, "+32 470 12 34 56", ValidAddress);

        guest.Email.ShouldBe("jan@example.com");
    }

    /// <summary>
    /// ! only the case and the spaces change, a +tag or a dot can be another mailbox at some providers
    /// </summary>
    [Theory]
    [InlineData("Jan+Hotel@Gmail.com", "jan+hotel@gmail.com")]
    [InlineData("Jan.Janssens@Gmail.com", "jan.janssens@gmail.com")]
    public void KeepTagsAndDotsOfTheEmail(string email, string expected)
    {
        Guest.NormalizeEmail(email).ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("")]
    public void NotBeCreatedWithAnInvalidEmail(string? email)
    {
        Action act = () => new Guest("Jan Janssens", email!, "+32 470 12 34 56", ValidAddress);

        act.ShouldThrow<ArgumentException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("")]
    public void NotBeCreatedWithAnInvalidPhone(string? phone)
    {
        Action act = () => new Guest("Jan Janssens", "jan@example.com", phone!, ValidAddress);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void NotBeCreatedWithoutAnAddress()
    {
        Action act = () => new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", null!);

        act.ShouldThrow<ArgumentNullException>();
    }

    [Theory]
    [InlineData(null, "Belgium")]
    [InlineData("  ", "Belgium")]
    [InlineData("Koningstraat 12", null)]
    [InlineData("Koningstraat 12", "  ")]
    public void NotHaveAnAddressWithMissingRequiredFields(string? addressLine1, string? country)
    {
        Action act = () => new GuestAddress(addressLine1!, null, country!);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void HaveEqualAddressesWhenAllFieldsAreEqual()
    {
        var address1 = new GuestAddress("Koningstraat 12", "Bus 3A", "Belgium");
        var address2 = new GuestAddress("Koningstraat 12", "Bus 3A", "Belgium");

        address1.ShouldBe(address2);
    }

    // ──────────────────────────────────────────────
    // GDPR erasure
    // ──────────────────────────────────────────────

    private static readonly DateTime ErasedAt = new(2026, 11, 27, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void EraseTheNameEmailPhoneAndStreet()
    {
        var guest = new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", "bus 3", "Belgium"));

        guest.Anonymize(ErasedAt);

        guest.Name.ShouldBe(Guest.AnonymizedName);
        guest.Email.ShouldBe(Guest.AnonymizedEmail(guest.Id));
        guest.Phone.ShouldBeEmpty();
        guest.Address.AddressLine1.ShouldBeEmpty();
        guest.Address.AddressLine2.ShouldBeNull();
        guest.IsAnonymized.ShouldBeTrue();
        guest.AnonymizedAt.ShouldBe(ErasedAt);
    }

    [Fact]
    public void KeepTheCountryWhenErased()
    {
        var guest = new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", ValidAddress);

        guest.Anonymize(ErasedAt);

        guest.Address.Country.ShouldBe("Belgium");
    }

    [Fact]
    public void UseAnEmailNoMailCanReach()
    {
        // .invalid is reserved (RFC 2606), so a confirmation can never go to a stranger
        Guest.AnonymizedEmail(42).ShouldBe("deleted-42@deleted.invalid");
    }

    [Fact]
    public void NotBeErasedTwice()
    {
        var guest = new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", ValidAddress);
        guest.Anonymize(ErasedAt);

        Should.Throw<InvalidOperationException>(() => guest.Anonymize(ErasedAt));
    }

    [Fact]
    public void BeKnownUntilErased()
    {
        new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", ValidAddress).IsAnonymized.ShouldBeFalse();
    }
}
