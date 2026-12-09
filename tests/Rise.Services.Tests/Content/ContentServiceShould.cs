using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Content;
using Rise.Persistence;
using Rise.Services.Content;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Content;

namespace Rise.Services.Tests.Content;

[Collection(DatabaseCollection.Name)]
public class ContentServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ReturnAllEditablePages()
    {
        await using var db = database.CreateDbContext();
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
        await using var db = database.CreateDbContext();
        db.ContentEntries.Add(new ContentEntry("home", "hero.title", "en", ContentType.Text, "English Custom Title"));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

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
        await using var db = database.CreateDbContext();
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
        await using var db = database.CreateDbContext();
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
    public async Task KeepTheLegalPageWithoutTextFields()
    {
        // * the legal tab manages pdfs (LegalDocumentService), the old placeholder texts are gone
        await using var db = database.CreateDbContext();
        var service = new ContentService(db);

        var page = await service.GetPageAsync("legal", "de");
        var update = await service.UpdatePageAsync(new ContentRequest.UpdatePage
        {
            PageKey = "legal",
            Language = "en",
            Entries = [new ContentRequest.UpdateEntry { FieldKey = "privacy.title", Value = "Privacy" }],
        });

        page.IsSuccess.ShouldBeTrue();
        page.Value.IsLocalized.ShouldBeFalse();
        page.Value.Entries.ShouldBeEmpty();
        update.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task ReturnNotFoundForUnknownPage()
    {
        await using var db = database.CreateDbContext();
        var service = new ContentService(db);

        var result = await service.GetPageAsync("unknown-page", "en");

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnInvalidWhenDuplicateFieldKeysAreSubmitted()
    {
        await using var db = database.CreateDbContext();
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

    [Fact]
    public async Task RefuseAnEmptyTextAndSaveNothingOfTheRequest()
    {
        await using (var db = database.CreateDbContext())
        {
            var result = await new ContentService(db).UpdatePageAsync(new ContentRequest.UpdatePage
            {
                PageKey = "estate",
                Language = "de",
                Entries =
                [
                    new ContentRequest.UpdateEntry { FieldKey = "hero.title", Value = "Ein ruhiger Aufenthalt" },
                    new ContentRequest.UpdateEntry { FieldKey = "story.title", Value = "   " },
                ],
            });

            result.Status.ShouldBe(ResultStatus.Invalid);
            var error = result.ValidationErrors.ShouldHaveSingleItem();
            error.Identifier.ShouldBe("story.title");
            error.ErrorMessage.ShouldBe("Story title is required.");
        }

        await using var check = database.CreateDbContext();
        check.ContentEntries.ShouldBeEmpty();
    }

    [Fact]
    public async Task KeepTheOtherLanguagesWhenOneLanguageIsSaved()
    {
        await using (var arrange = database.CreateDbContext())
        {
            arrange.ContentEntries.AddRange(
                new ContentEntry("estate", "hero.title", "en", ContentType.Text, "A slower stay"),
                new ContentEntry("estate", "hero.title", "de", ContentType.Text, "Ein ruhiger Aufenthalt"));
            await arrange.SaveChangesAsync();
        }

        await using (var act = database.CreateDbContext())
        {
            var result = await new ContentService(act).UpdatePageAsync(new ContentRequest.UpdatePage
            {
                PageKey = "estate",
                Language = "de",
                Entries = [new ContentRequest.UpdateEntry { FieldKey = "hero.title", Value = "Langsame Tage in der Gallura" }],
            });
            result.IsSuccess.ShouldBeTrue();
        }

        await using var assert = database.CreateDbContext();
        var service = new ContentService(assert);
        (await service.GetPageAsync("estate", "en")).Value.Get("hero.title").ShouldBe("A slower stay");
        (await service.GetPageAsync("estate", "de")).Value.Get("hero.title").ShouldBe("Langsame Tage in der Gallura");
    }

    [Fact]
    public async Task TellInEnglishWhichLanguagesFollowTheEnglishValue()
    {
        await using (var arrange = database.CreateDbContext())
        {
            arrange.ContentEntries.AddRange(
                new ContentEntry("estate", "hero.image", "en", ContentType.Image, "api/media/1"),
                new ContentEntry("estate", "hero.image", "fr", ContentType.Image, "api/media/2"));
            await arrange.SaveChangesAsync();
        }

        await using var db = database.CreateDbContext();
        var service = new ContentService(db);

        var english = (await service.GetPageAsync("estate", "en")).Value.Entries.Single(e => e.FieldKey == "hero.image");
        english.FollowedBy.ShouldBe(["nl", "de", "it", "pl"]);
        (await service.GetPageAsync("estate", "fr")).Value.Entries.Single(e => e.FieldKey == "hero.image").FollowedBy.ShouldBeEmpty();
    }

    [Fact]
    public async Task ChangeAnImageForEnglishOnly()
    {
        await using (var arrange = database.CreateDbContext())
        {
            arrange.ContentEntries.AddRange(
                new ContentEntry("estate", "hero.image", "en", ContentType.Image, "api/media/1"),
                new ContentEntry("estate", "hero.image", "fr", ContentType.Image, "api/media/2"));
            await arrange.SaveChangesAsync();
        }

        await using (var act = database.CreateDbContext())
        {
            var result = await new ContentService(act).UpdatePageAsync(new ContentRequest.UpdatePage
            {
                PageKey = "estate",
                Language = "en",
                EnglishOnly = true,
                Entries = [new ContentRequest.UpdateEntry { FieldKey = "hero.image", Value = "api/media/3" }],
            });

            result.IsSuccess.ShouldBeTrue();
            result.Value.Entries.Single(e => e.FieldKey == "hero.image").FollowedBy.ShouldBeEmpty();
        }

        await using var assert = database.CreateDbContext();
        var service = new ContentService(assert);
        foreach (var (language, expected) in new[] { ("en", "api/media/3"), ("fr", "api/media/2"), ("nl", "api/media/1"), ("pl", "api/media/1") })
        {
            var image = (await service.GetPageAsync("estate", language)).Value.Entries.Single(e => e.FieldKey == "hero.image");
            image.Value.ShouldBe(expected, $"image in {language}");
        }
    }

    [Fact]
    public async Task ChangeAnImageForTheLanguagesThatFollowEnglishByDefault()
    {
        await using (var act = database.CreateDbContext())
        {
            var result = await new ContentService(act).UpdatePageAsync(new ContentRequest.UpdatePage
            {
                PageKey = "estate",
                Language = "en",
                Entries = [new ContentRequest.UpdateEntry { FieldKey = "hero.image", Value = "api/media/3" }],
            });
            result.IsSuccess.ShouldBeTrue();
        }

        await using var assert = database.CreateDbContext();
        var german = (await new ContentService(assert).GetPageAsync("estate", "de")).Value.Entries.Single(e => e.FieldKey == "hero.image");
        german.Value.ShouldBe("api/media/3");
        german.IsFallback.ShouldBeTrue();
    }

    [Fact]
    public async Task KeepTheDefaultImageInTheOtherLanguagesWhenEnglishOnlyChangesIt()
    {
        await using (var act = database.CreateDbContext())
        {
            (await new ContentService(act).UpdatePageAsync(new ContentRequest.UpdatePage
            {
                PageKey = "estate",
                Language = "en",
                EnglishOnly = true,
                Entries = [new ContentRequest.UpdateEntry { FieldKey = "gallery.image.2", Value = "api/media/5" }],
            })).IsSuccess.ShouldBeTrue();
        }

        await using var assert = database.CreateDbContext();
        (await new ContentService(assert).GetPageAsync("estate", "it")).Value.Get("gallery.image.2").ShouldBe("images/home/estate-2.jpg");
    }

    [Fact]
    public async Task StillAcceptAnEmptyImageToGoBackToTheEnglishOne()
    {
        await using (var arrange = database.CreateDbContext())
        {
            arrange.ContentEntries.Add(new ContentEntry("estate", "gallery.image.1", "fr", ContentType.Image, "api/media/4"));
            await arrange.SaveChangesAsync();
        }

        await using var db = database.CreateDbContext();
        var result = await new ContentService(db).UpdatePageAsync(new ContentRequest.UpdatePage
        {
            PageKey = "estate",
            Language = "fr",
            Entries = [new ContentRequest.UpdateEntry { FieldKey = "gallery.image.1", Value = string.Empty }],
        });

        result.IsSuccess.ShouldBeTrue();
        var image = result.Value.Entries.Single(e => e.FieldKey == "gallery.image.1");
        image.IsFallback.ShouldBeTrue();
        image.Value.ShouldBe("images/home/estate.jpg");
    }
}
