using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Content;
using Rise.Persistence;
using Rise.Services.Content;
using Rise.Shared.Content;

namespace Rise.Services.Tests.Content;

public class ContentServiceShould
{
    private static ApplicationDbContext CreateDbContext(string name)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task ReturnAllEditablePages()
    {
        await using var db = CreateDbContext(nameof(ReturnAllEditablePages));
        var service = new ContentService(db);

        var result = await service.GetPagesAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Items.Select(x => x.PageKey).ShouldContain("home");
        result.Value.Items.Select(x => x.PageKey).ShouldContain("estate");
        result.Value.Items.Select(x => x.PageKey).ShouldContain("legal");
    }

    [Fact]
    public async Task FallBackToEnglishWhenTranslationIsMissing()
    {
        await using var db = CreateDbContext(nameof(FallBackToEnglishWhenTranslationIsMissing));
        db.ContentEntries.Add(new ContentEntry("home", "hero.title", "en", ContentType.Text, "English Custom Title"));
        await db.SaveChangesAsync();

        var service = new ContentService(db);
        var result = await service.GetPageAsync("home", "fr");

        result.IsSuccess.ShouldBeTrue();
        var title = result.Value.Entries.Single(x => x.FieldKey == "hero.title");
        title.Value.ShouldBe("English Custom Title");
        title.IsFallback.ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateAndReturnLocalizedPageContent()
    {
        await using var db = CreateDbContext(nameof(UpdateAndReturnLocalizedPageContent));
        var service = new ContentService(db);

        var update = await service.UpdatePageAsync(new ContentRequest.UpdatePage
        {
            PageKey = "home",
            Language = "fr",
            Entries =
            [
                new ContentRequest.UpdateEntry { FieldKey = "hero.title", Value = "Une retraite paisible en Sardaigne" },
                new ContentRequest.UpdateEntry { FieldKey = "hero.image.1", Value = "/images/custom-hero.jpg" },
            ],
        });

        update.IsSuccess.ShouldBeTrue();
        var title = update.Value.Entries.Single(x => x.FieldKey == "hero.title");
        title.Value.ShouldBe("Une retraite paisible en Sardaigne");
        title.IsFallback.ShouldBeFalse();

        var image = update.Value.Entries.Single(x => x.FieldKey == "hero.image.1");
        image.Value.ShouldBe("/images/custom-hero.jpg");
        image.Type.ShouldBe(ContentDto.ImageType);
    }

    [Fact]
    public async Task ResetNonDefaultLanguageBackToFallback()
    {
        await using var db = CreateDbContext(nameof(ResetNonDefaultLanguageBackToFallback));
        var service = new ContentService(db);

        await service.UpdatePageAsync(new ContentRequest.UpdatePage
        {
            PageKey = "estate",
            Language = "nl",
            Entries = [new ContentRequest.UpdateEntry { FieldKey = "hero.title", Value = "Het Domein" }],
        });

        var reset = await service.ResetPageAsync(new ContentRequest.ResetPage
        {
            PageKey = "estate",
            Language = "nl",
        });

        reset.IsSuccess.ShouldBeTrue();
        var title = reset.Value.Entries.Single(x => x.FieldKey == "hero.title");
        title.IsFallback.ShouldBeTrue();
        title.Value.ShouldBe(title.DefaultValue);
    }

    [Fact]
    public async Task ShareLegalContentAcrossAllLanguages()
    {
        await using var db = CreateDbContext(nameof(ShareLegalContentAcrossAllLanguages));
        var service = new ContentService(db);

        await service.UpdatePageAsync(new ContentRequest.UpdatePage
        {
            PageKey = "legal",
            Language = "fr",
            Entries = [new ContentRequest.UpdateEntry { FieldKey = "privacy.title", Value = "Privacy PDF" }],
        });

        var deResult = await service.GetPageAsync("legal", "de");
        deResult.IsSuccess.ShouldBeTrue();
        deResult.Value.IsLocalized.ShouldBeFalse();
        var title = deResult.Value.Entries.Single(x => x.FieldKey == "privacy.title");
        title.Value.ShouldBe("Privacy PDF");
        title.IsFallback.ShouldBeFalse();
    }

    [Fact]
    public async Task ReturnNotFoundForUnknownPage()
    {
        await using var db = CreateDbContext(nameof(ReturnNotFoundForUnknownPage));
        var service = new ContentService(db);

        var result = await service.GetPageAsync("unknown-page", "en");

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnInvalidWhenDuplicateFieldKeysAreSubmitted()
    {
        await using var db = CreateDbContext(nameof(ReturnInvalidWhenDuplicateFieldKeysAreSubmitted));
        var service = new ContentService(db);

        var result = await service.UpdatePageAsync(new ContentRequest.UpdatePage
        {
            PageKey = "home",
            Language = "en",
            Entries =
            [
                new ContentRequest.UpdateEntry { FieldKey = "hero.title", Value = "First" },
                new ContentRequest.UpdateEntry { FieldKey = "Hero.Title", Value = "Second" },
            ],
        });

        result.Status.ShouldBe(ResultStatus.Invalid);
        db.ContentEntries.ShouldBeEmpty();
    }
}
