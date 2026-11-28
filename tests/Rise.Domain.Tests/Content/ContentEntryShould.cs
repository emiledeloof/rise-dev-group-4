using Rise.Domain.Content;

namespace Rise.Domain.Tests.Content;

public class ContentEntryShould
{
    [Fact]
    public void BeCreatedWithNormalizedKeysAndTrimmedValue()
    {
        var entry = new ContentEntry(" Home ", " Hero.Title ", " FR ", ContentType.Text, "  Bienvenue  ");

        entry.PageKey.ShouldBe("home");
        entry.FieldKey.ShouldBe("hero.title");
        entry.Language.ShouldBe("fr");
        entry.Type.ShouldBe(ContentType.Text);
        entry.Value.ShouldBe("Bienvenue");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectBlankKeys(string key)
    {
        Should.Throw<ArgumentException>(() => new ContentEntry(key, "hero.title", "en", ContentType.Text, "Hello"));
        Should.Throw<ArgumentException>(() => new ContentEntry("home", key, "en", ContentType.Text, "Hello"));
    }

    [Fact]
    public void RejectUnsupportedLanguage()
    {
        Should.Throw<ArgumentException>(() => new ContentEntry("home", "hero.title", "es", ContentType.Text, "Hola"));
    }

    [Fact]
    public void UpdateValueAndTrim()
    {
        var entry = new ContentEntry("home", "hero.title", "en", ContentType.Text, "Initial");

        entry.UpdateValue("  Updated title  ");

        entry.Value.ShouldBe("Updated title");
    }
}
