using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Content;
using Rise.Persistence;
using NSubstitute;
using Rise.Services.Content;
using Rise.Services.Translation;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Content;

namespace Rise.Services.Tests.Content;

[Collection(DatabaseCollection.Name)]
public class ContentServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private readonly ITextTranslator _translator = CreateTranslator();

    // "translates" by putting the target language in front of every text
    private static ITextTranslator CreateTranslator()
    {
        var translator = Substitute.For<ITextTranslator>();
        translator.TranslateHtmlAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(call => Prefixed(call.ArgAt<IReadOnlyList<string>>(0), call.ArgAt<IReadOnlyList<string>>(2)));
        return translator;
    }

    private static Result<IReadOnlyDictionary<string, IReadOnlyList<string>>> Prefixed(IReadOnlyList<string> texts, IReadOnlyList<string> targets)
        => Result.Success<IReadOnlyDictionary<string, IReadOnlyList<string>>>(targets.ToDictionary(
            target => target, IReadOnlyList<string> (target) => texts.Select(t => $"[{target}] {t}").ToList()));

    [Fact]
    public async Task ReturnAllEditablePages()
    {
        await using var db = database.CreateDbContext();
        var service = new ContentService(db, _translator);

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

        var service = new ContentService(db, _translator);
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
        var service = new ContentService(db, _translator);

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
        var service = new ContentService(db, _translator);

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
        var service = new ContentService(db, _translator);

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
        var service = new ContentService(db, _translator);

        var result = await service.GetPageAsync("unknown-page", "en");

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnInvalidWhenDuplicateFieldKeysAreSubmitted()
    {
        await using var db = database.CreateDbContext();
        var service = new ContentService(db, _translator);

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
            var result = await new ContentService(db, _translator).UpdatePageAsync(new ContentRequest.UpdatePage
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
            var result = await new ContentService(act, _translator).UpdatePageAsync(new ContentRequest.UpdatePage
            {
                PageKey = "estate",
                Language = "de",
                Entries = [new ContentRequest.UpdateEntry { FieldKey = "hero.title", Value = "Langsame Tage in der Gallura" }],
            });
            result.IsSuccess.ShouldBeTrue();
        }

        await using var assert = database.CreateDbContext();
        var service = new ContentService(assert, _translator);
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
        var service = new ContentService(db, _translator);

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
            var result = await new ContentService(act, _translator).UpdatePageAsync(new ContentRequest.UpdatePage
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
        var service = new ContentService(assert, _translator);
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
            var result = await new ContentService(act, _translator).UpdatePageAsync(new ContentRequest.UpdatePage
            {
                PageKey = "estate",
                Language = "en",
                Entries = [new ContentRequest.UpdateEntry { FieldKey = "hero.image", Value = "api/media/3" }],
            });
            result.IsSuccess.ShouldBeTrue();
        }

        await using var assert = database.CreateDbContext();
        var german = (await new ContentService(assert, _translator).GetPageAsync("estate", "de")).Value.Entries.Single(e => e.FieldKey == "hero.image");
        german.Value.ShouldBe("api/media/3");
        german.IsFallback.ShouldBeTrue();
    }

    [Fact]
    public async Task KeepTheDefaultImageInTheOtherLanguagesWhenEnglishOnlyChangesIt()
    {
        await using (var act = database.CreateDbContext())
        {
            (await new ContentService(act, _translator).UpdatePageAsync(new ContentRequest.UpdatePage
            {
                PageKey = "estate",
                Language = "en",
                EnglishOnly = true,
                Entries = [new ContentRequest.UpdateEntry { FieldKey = "gallery.image.2", Value = "api/media/5" }],
            })).IsSuccess.ShouldBeTrue();
        }

        await using var assert = database.CreateDbContext();
        (await new ContentService(assert, _translator).GetPageAsync("estate", "it")).Value.Get("gallery.image.2").ShouldBe("images/home/estate-2.jpg");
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
        var result = await new ContentService(db, _translator).UpdatePageAsync(new ContentRequest.UpdatePage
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

    [Fact]
    public async Task TranslateEveryTextOfAPageIntoTheOtherLanguages()
    {
        await using (var arrange = database.CreateDbContext())
        {
            arrange.ContentEntries.Add(new ContentEntry("home", "hero.title", "en", ContentType.Text, "Vines & granite"));
            await arrange.SaveChangesAsync();
        }

        await using (var db = database.CreateDbContext())
        {
            var result = await new ContentService(db, _translator).TranslatePageAsync(new ContentRequest.Translate { PageKey = "home", Language = "en" });

            result.IsSuccess.ShouldBeTrue();
            result.Value.ShouldBe(["nl", "fr", "de", "it", "pl"], ignoreOrder: true);
        }

        await using var assert = database.CreateDbContext();
        var dutch = (await new ContentService(assert, _translator).GetPageAsync("home", "nl")).Value;
        // the text goes html encoded to the translator and comes back as plain text
        dutch.Get("hero.title").ShouldBe("[nl] Vines & granite");
        dutch.Get("estate.cta").ShouldBe("[nl] Discover the estate");
        dutch.Entries.Where(e => e.Type == ContentDto.TextType).ShouldAllBe(e => !e.IsFallback);
    }

    [Fact]
    public async Task LeaveTheImagesAloneWhenTranslating()
    {
        await using (var db = database.CreateDbContext())
            (await new ContentService(db, _translator).TranslatePageAsync(new ContentRequest.Translate { PageKey = "home", Language = "en" })).IsSuccess.ShouldBeTrue();

        await using var assert = database.CreateDbContext();
        (await assert.ContentEntries.AnyAsync(x => x.Type == ContentType.Image)).ShouldBeFalse();
    }

    [Fact]
    public async Task OverwriteAnExistingTranslation()
    {
        await using (var arrange = database.CreateDbContext())
        {
            arrange.ContentEntries.Add(new ContentEntry("home", "hero.title", "fr", ContentType.Text, "Ancien titre"));
            await arrange.SaveChangesAsync();
        }

        await using (var db = database.CreateDbContext())
            (await new ContentService(db, _translator).TranslatePageAsync(new ContentRequest.Translate { PageKey = "home", Language = "en" })).IsSuccess.ShouldBeTrue();

        await using var assert = database.CreateDbContext();
        (await assert.ContentEntries.Where(x => x.FieldKey == "hero.title" && x.Language == "fr").Select(x => x.Value).ToListAsync())
            .ShouldBe(["[fr] Slow days among vines and granite"]);
    }

    [Fact]
    public async Task RefuseToTranslateThePageThatIsTheSameInEveryLanguage()
    {
        await using var db = database.CreateDbContext();

        var result = await new ContentService(db, _translator).TranslatePageAsync(new ContentRequest.Translate { PageKey = "legal", Language = "en" });

        result.Status.ShouldBe(ResultStatus.Invalid);
        await _translator.DidNotReceiveWithAnyArgs().TranslateHtmlAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task TranslateOnlyTheOwnTextsOfAnOtherLanguage()
    {
        await using (var arrange = database.CreateDbContext())
        {
            arrange.ContentEntries.Add(new ContentEntry("estate", "hero.title", "de", ContentType.Text, "Ein ruhiger Aufenthalt"));
            arrange.ContentEntries.Add(new ContentEntry("estate", "hero.text", "nl", ContentType.Text, "Eigen Nederlandse tekst"));
            await arrange.SaveChangesAsync();
        }

        await using (var db = database.CreateDbContext())
            (await new ContentService(db, _translator).TranslatePageAsync(new ContentRequest.Translate { PageKey = "estate", Language = "de" })).IsSuccess.ShouldBeTrue();

        await using var assert = database.CreateDbContext();
        var dutch = (await new ContentService(assert, _translator).GetPageAsync("estate", "nl")).Value;
        dutch.Get("hero.title").ShouldBe("[nl] Ein ruhiger Aufenthalt");
        // the German page shows the English text here, the Dutch one keeps its own
        dutch.Get("hero.text").ShouldBe("Eigen Nederlandse tekst");
        (await assert.ContentEntries.CountAsync(x => x.Language == "en")).ShouldBe(1);
        (await assert.ContentEntries.Where(x => x.Language == "en").Select(x => x.Value).SingleAsync()).ShouldBe("[en] Ein ruhiger Aufenthalt");
    }

    [Fact]
    public async Task TranslateOnlyTheChosenTexts()
    {
        await using (var arrange = database.CreateDbContext())
        {
            arrange.ContentEntries.Add(new ContentEntry("estate", "hero.text", "nl", ContentType.Text, "Eigen Nederlandse tekst"));
            await arrange.SaveChangesAsync();
        }

        await using (var db = database.CreateDbContext())
        {
            var result = await new ContentService(db, _translator).TranslatePageAsync(
                new ContentRequest.Translate { PageKey = "estate", Language = "en", FieldKeys = ["Hero.Title"] });
            result.IsSuccess.ShouldBeTrue();
        }

        await using var assert = database.CreateDbContext();
        var dutch = (await new ContentService(assert, _translator).GetPageAsync("estate", "nl")).Value;
        dutch.Get("hero.title").ShouldBe("[nl] A slower stay in the heart of Gallura");
        dutch.Get("hero.text").ShouldBe("Eigen Nederlandse tekst");
        // 1 own Dutch text + the title in 5 languages
        (await assert.ContentEntries.CountAsync()).ShouldBe(6);
    }

    [Theory]
    [InlineData("unknown.field")]
    [InlineData("hero.image")]
    public async Task RefuseChosenTextsThatCannotBeTranslated(string fieldKey)
    {
        await using var db = database.CreateDbContext();

        var result = await new ContentService(db, _translator).TranslatePageAsync(
            new ContentRequest.Translate { PageKey = "estate", Language = "en", FieldKeys = [fieldKey] });

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("None of the chosen texts can be translated.");
        await _translator.DidNotReceiveWithAnyArgs().TranslateHtmlAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task RefuseToTranslateALanguageWithoutTextsOfItsOwn()
    {
        await using var db = database.CreateDbContext();

        var result = await new ContentService(db, _translator).TranslatePageAsync(new ContentRequest.Translate { PageKey = "home", Language = "fr" });

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("The French page has no texts of its own yet, save one before translating.");
        await _translator.DidNotReceiveWithAnyArgs().TranslateHtmlAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task SaveNothingWhenTheTranslatorFails()
    {
        _translator.TranslateHtmlAsync(Arg.Any<IReadOnlyList<string>>(), "en", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Error());

        await using (var db = database.CreateDbContext())
        {
            var result = await new ContentService(db, _translator).TranslatePageAsync(new ContentRequest.Translate { PageKey = "home", Language = "en" });

            result.Status.ShouldBe(ResultStatus.Error);
            result.Errors.ShouldHaveSingleItem().ShouldBe(TextTranslatorExtensions.UnavailableMessage);
        }

        await using var assert = database.CreateDbContext();
        (await assert.ContentEntries.AnyAsync()).ShouldBeFalse();
    }
}
