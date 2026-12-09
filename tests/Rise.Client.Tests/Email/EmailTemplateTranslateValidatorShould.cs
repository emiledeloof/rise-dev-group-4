using Rise.Shared.Email;
using Shouldly;

namespace Rise.Client.Email;

public class EmailTemplateTranslateValidatorShould
{
    [Theory]
    [InlineData("en")]
    [InlineData(" PL ")]
    public void AcceptASupportedLanguage(string language)
    {
        var result = new EmailTemplateRequest.Translate.Validator()
            .Validate(new EmailTemplateRequest.Translate { Id = 1, Language = language });

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void RejectAnUnsupportedLanguage()
    {
        var result = new EmailTemplateRequest.Translate.Validator()
            .Validate(new EmailTemplateRequest.Translate { Id = 1, Language = "es" });

        result.Errors.ShouldContain(e => e.ErrorMessage == "Unsupported language.");
    }

    [Fact]
    public void RejectAMissingTemplate()
    {
        var result = new EmailTemplateRequest.Translate.Validator()
            .Validate(new EmailTemplateRequest.Translate { Id = 0, Language = "en" });

        result.IsValid.ShouldBeFalse();
    }
}
