using Rise.Shared.Email;
using Shouldly;

namespace Rise.Client.Email;

public class EmailTemplateGetByKeyValidatorShould
{
    private static EmailTemplateRequest.GetByKey Request(string language) => new()
    {
        Key = "BookingConfirmation",
        Language = language,
    };

    [Theory]
    [InlineData("en")]
    [InlineData("fr")]
    [InlineData(" PL ")]
    public void AcceptASupportedLanguage(string language)
    {
        var result = new EmailTemplateRequest.GetByKey.Validator().Validate(Request(language));

        result.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("es")]
    public void RejectAnUnsupportedLanguage(string language)
    {
        var result = new EmailTemplateRequest.GetByKey.Validator().Validate(Request(language));

        result.Errors.ShouldContain(e => e.PropertyName == nameof(EmailTemplateRequest.GetByKey.Language));
    }
}
