using Rise.Shared.Content;
using Shouldly;

namespace Rise.Client.Tests.Content;

public class ContentRequestValidatorShould
{
    private readonly ContentRequest.UpdatePage.Validator _updateValidator = new();
    private readonly ContentRequest.ResetPage.Validator _resetValidator = new();
    private readonly ContentRequest.Translate.Validator _translateValidator = new();

    [Fact]
    public void AcceptValidUpdateRequest()
    {
        var request = new ContentRequest.UpdatePage
        {
            PageKey = "home",
            Language = "fr",
            Entries =
            [
                new ContentRequest.UpdateEntry { FieldKey = "hero.title", Value = "Bienvenue" }
            ],
        };

        _updateValidator.Validate(request).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void AcceptValidTranslateRequest()
    {
        _translateValidator.Validate(new ContentRequest.Translate { PageKey = "home", Language = "nl" }).IsValid.ShouldBeTrue();
        _translateValidator.Validate(new ContentRequest.Translate { PageKey = "home", Language = "nl", FieldKeys = ["hero.title"] }).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void RejectAnEmptyOrTooLongFieldKeyToTranslate()
    {
        _translateValidator.Validate(new ContentRequest.Translate { PageKey = "home", Language = "en", FieldKeys = [" "] }).IsValid.ShouldBeFalse();
        _translateValidator.Validate(new ContentRequest.Translate { PageKey = "home", Language = "en", FieldKeys = [new string('a', 101)] }).IsValid.ShouldBeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectMissingPageKey(string pageKey)
    {
        var request = new ContentRequest.UpdatePage { PageKey = pageKey, Language = "en" };

        _updateValidator.Validate(request).IsValid.ShouldBeFalse();
        _resetValidator.Validate(new ContentRequest.ResetPage { PageKey = pageKey, Language = "en" }).IsValid.ShouldBeFalse();
        _translateValidator.Validate(new ContentRequest.Translate { PageKey = pageKey, Language = "en" }).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RejectUnsupportedLanguage()
    {
        var request = new ContentRequest.UpdatePage { PageKey = "home", Language = "es" };

        _updateValidator.Validate(request).IsValid.ShouldBeFalse();
        _resetValidator.Validate(new ContentRequest.ResetPage { PageKey = "home", Language = "es" }).IsValid.ShouldBeFalse();
        _translateValidator.Validate(new ContentRequest.Translate { PageKey = "home", Language = "es" }).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RejectDuplicateFieldKeysCaseInsensitively()
    {
        var request = new ContentRequest.UpdatePage
        {
            PageKey = "home",
            Language = "en",
            Entries =
            [
                new ContentRequest.UpdateEntry { FieldKey = "hero.title", Value = "First" },
                new ContentRequest.UpdateEntry { FieldKey = " Hero.Title ", Value = "Second" },
            ],
        };

        _updateValidator.Validate(request).IsValid.ShouldBeFalse();
    }
}
