using Rise.Domain.Contact;
using Rise.Shared.Contact;

namespace Rise.Services.Tests.Contact;

/// <summary>
/// Unit tests ensuring <see cref="ContactFormRequest.Create.Validator"/> stays aligned with <see cref="ContactRequest"/>.
/// </summary>
public class ContactFormRequestValidatorShould
{
    private readonly ContactFormRequest.Create.Validator _validator = new();

    private static ContactFormRequest.Create ValidRequest(string email = "guest@example.com") => new()
    {
        Name = "Jan Janssens",
        Email = email,
        Subject = "Room inquiry",
        Message = "Is a room available in July?",
    };

    [Fact]
    public void ProduceEachRequiredMessageOnceForEmptyRequest()
    {
        var result = _validator.Validate(new ContactFormRequest.Create());

        result.IsValid.ShouldBeFalse();
        result.Errors.Select(e => e.ErrorMessage).ShouldBe([
            "Name is required.",
            "Email address is required.",
            "Subject is required.",
            "Message is required.",
        ]);
    }

    [Theory]
    [InlineData("a b@example.com")]
    [InlineData("user@ ")]
    [InlineData(" @example.com")]
    [InlineData("not-an-email")]
    [InlineData("a@b@example.com")]
    public void RejectInvalidEmailsBeforeEntityConstructionThrows(string invalidEmail)
    {
        var result = _validator.Validate(ValidRequest(invalidEmail));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ContactFormRequest.Create.Email));
    }

    [Theory]
    [InlineData("guest@example.com")]
    [InlineData("  guest+test@sub.example.com  ")]
    public void AcceptValidEmailsSupportedByEntity(string validEmail)
    {
        var result = _validator.Validate(ValidRequest(validEmail));

        result.IsValid.ShouldBeTrue();
    }
}
