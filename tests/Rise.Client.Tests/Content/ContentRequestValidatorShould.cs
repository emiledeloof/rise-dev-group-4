using Rise.Shared.Content;
using Shouldly;

namespace Rise.Client.Tests.Content;

public class ContentRequestValidatorShould
{
    private readonly ContentRequest.UpdatePage.Validator _updateValidator = new();
    private readonly ContentRequest.ResetPage.Validator _resetValidator = new();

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

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectMissingPageKey(string pageKey)
    {
        var request = new ContentRequest.UpdatePage { PageKey = pageKey, Language = "en" };

        _updateValidator.Validate(request).IsValid.ShouldBeFalse();
        _resetValidator.Validate(new ContentRequest.ResetPage { PageKey = pageKey, Language = "en" }).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RejectUnsupportedLanguage()
    {
        var request = new ContentRequest.UpdatePage { PageKey = "home", Language = "es" };

        _updateValidator.Validate(request).IsValid.ShouldBeFalse();
        _resetValidator.Validate(new ContentRequest.ResetPage { PageKey = "home", Language = "es" }).IsValid.ShouldBeFalse();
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
