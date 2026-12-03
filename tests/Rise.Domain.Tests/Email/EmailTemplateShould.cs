using Rise.Domain.Email;

namespace Rise.Domain.Tests.Email;

public class EmailTemplateShould
{
    private static EmailTemplate Template() => new("Key", "Name", "Subject EN", "<p>Body EN</p>", "Description");

    [Fact]
    public void BeCreatedWithItsDefaultLanguageTranslation()
    {
        var template = Template();

        template.Translations.ShouldHaveSingleItem().Language.ShouldBe("en");
        template.TranslationIn("en").Subject.ShouldBe("Subject EN");
    }

    [Fact]
    public void ChangeOnlyTheEditedLanguage()
    {
        var template = Template();
        template.SetTranslation("fr", "Sujet", "<p>Corps</p>");

        template.SetTranslation("FR", "Sujet modifié", "<p>Corps modifié</p>");

        template.TranslationIn("fr").Subject.ShouldBe("Sujet modifié");
        template.TranslationIn("en").Subject.ShouldBe("Subject EN");
        template.Translations.Count.ShouldBe(2);
    }

    [Fact]
    public void FallBackToTheDefaultLanguageWhenATranslationIsMissing()
    {
        var template = Template();

        template.HasTranslation("de").ShouldBeFalse();
        template.TranslationIn("de").Subject.ShouldBe("Subject EN");
    }

    [Fact]
    public void RejectAnUnsupportedLanguage()
    {
        var template = Template();

        Should.Throw<ArgumentException>(() => template.SetTranslation("es", "Asunto", "<p>Cuerpo</p>"));
    }
}
