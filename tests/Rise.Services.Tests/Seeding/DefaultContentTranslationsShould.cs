using Rise.Domain.Common;
using Rise.Domain.Content;
using Rise.Persistence.Seeding;

namespace Rise.Services.Tests.Seeding;

public class DefaultContentTranslationsShould
{
    private static readonly string[] OtherLanguages = Language.Supported.Where(l => l != Language.Default).ToArray();

    [Fact]
    public void TranslateOnlyTextFieldsOfTheCatalog()
    {
        foreach (var translation in DefaultContentTranslations.All)
        {
            var field = DefaultContentEntries.FindField(translation.PageKey, translation.FieldKey);

            field.ShouldNotBeNull($"{translation.PageKey}:{translation.FieldKey} is not in the catalog");
            field.Type.ShouldBe(ContentType.Text);
        }
    }

    [Fact]
    public void ShipEveryLanguageExceptTheDefaultOne()
        => DefaultContentTranslations.All.Select(t => t.Language).Distinct().Order()
            .ShouldBe(OtherLanguages.Order());

    [Fact]
    public void TranslateTheSameFieldsOnceInEveryLanguage()
    {
        var fieldsPerLanguage = DefaultContentTranslations.All
            .GroupBy(t => t.Language)
            .Select(g => g.Select(t => $"{t.PageKey}:{t.FieldKey}").ToList())
            .ToList();

        var first = fieldsPerLanguage[0];
        first.ShouldBeUnique();
        foreach (var fields in fieldsPerLanguage)
            fields.ShouldBe(first, ignoreOrder: true);
    }

    [Fact]
    public void TranslateEveryEstateTextButTheNameOfTheEstate()
    {
        var estateTexts = DefaultContentEntries.FieldsForPage("estate")
            .Where(f => f.Type == ContentType.Text)
            .Select(f => f.FieldKey)
            .ToList();

        var translated = DefaultContentTranslations.All
            .Where(t => t.PageKey == "estate" && t.Language == "fr")
            .Select(t => t.FieldKey);

        // ! the eyebrow of the hero is the name of the estate, the same in every language
        estateTexts.Except(translated).ShouldBe(["hero.eyebrow"]);
    }

    [Fact]
    public void TranslateEveryHomeText()
    {
        var homeTexts = DefaultContentEntries.FieldsForPage("home")
            .Where(f => f.Type == ContentType.Text)
            .Select(f => f.FieldKey);

        var translated = DefaultContentTranslations.All
            .Where(t => t.PageKey == "home" && t.Language == "fr")
            .Select(t => t.FieldKey);

        translated.ShouldBe(homeTexts, ignoreOrder: true);
    }

    [Fact]
    public void TranslateEveryRoomsText()
    {
        var roomsTexts = DefaultContentEntries.FieldsForPage("rooms")
            .Where(f => f.Type == ContentType.Text)
            .Select(f => f.FieldKey);

        var translated = DefaultContentTranslations.All
            .Where(t => t.PageKey == "rooms" && t.Language == "pl")
            .Select(t => t.FieldKey);

        translated.ShouldBe(roomsTexts, ignoreOrder: true);
    }

    [Fact]
    public void NeverShipAnEmptyText()
        => DefaultContentTranslations.All.ShouldAllBe(t => !string.IsNullOrWhiteSpace(t.Value));
}
