using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Rise.Client.Common;
using Rise.Client.Content;
using Rise.Client.Media;
using Microsoft.AspNetCore.Components.Forms;
using Rise.Shared.Common;
using Rise.Shared.Content;
using Rise.Shared.Media;
using Shouldly;

namespace Rise.Client.Tests.Content;

public class ContentManagerShould : BunitContext
{
    private readonly FakeContentService _contentService = new();
    private readonly FakeMediaService _mediaService = new();
    private readonly ToastService _toasts = new();

    public ContentManagerShould()
    {
        Services.AddSingleton<IContentService>(_contentService);
        Services.AddSingleton<IMediaService>(_mediaService);
        Services.AddSingleton(_toasts);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void RenderPageTabsAndLanguageSwitcher()
    {
        var cut = Render<ContentManager>();

        cut.FindAll(".cm-tab").Select(t => t.TextContent.Trim()).ShouldBe(["Home", "Estate", "Rooms", "Legal", "Social media"]);
        cut.FindAll(".language-switcher-btn").Select(b => b.TextContent.Trim())
            .ShouldBe(Languages.Supported.Select(l => l.ToUpperInvariant()));
        cut.Find(".language-switcher-btn.is-active").TextContent.Trim().ShouldBe("EN");
        cut.Find(".cm-tab-title").TextContent.Trim().ShouldBe("Home — English");
    }

    [Fact]
    public void HideLanguageSwitcherForSharedPagesLikeLegal()
    {
        var cut = Render<ContentManager>();

        cut.FindAll(".cm-tab").Single(t => t.TextContent.Trim() == "Legal").Click();

        cut.FindAll(".language-switcher-btn").ShouldBeEmpty();
        cut.Find(".cm-shared-tag").TextContent.Trim().ShouldBe("Shared across all languages");
        cut.Find(".cm-tab-title").TextContent.Trim().ShouldBe("Legal — All languages");
    }

    [Fact]
    public void SwitchPageTabs()
    {
        var cut = Render<ContentManager>();

        cut.FindAll(".cm-tab")[1].Click();

        cut.Find(".cm-tab.is-active").TextContent.Trim().ShouldBe("Estate");
        cut.Find(".cm-tab-title").TextContent.Trim().ShouldBe("Estate — English");
    }

    [Fact]
    public void SwitchLanguage()
    {
        var cut = Render<ContentManager>();

        cut.FindAll(".language-switcher-btn").Single(b => b.TextContent.Trim() == "FR").Click();

        cut.Find(".language-switcher-btn.is-active").TextContent.Trim().ShouldBe("FR");
        cut.Find(".cm-tab-title").TextContent.Trim().ShouldBe("Home — French");
    }

    // the home in English and French: the hero logo, one slide with its own french image and one that shows the English one
    private void ArrangeHome()
    {
        _contentService.Entries["home:en"] =
        [
            FakeContentService.Image("hero.logo", "images/home/logo-white.png"),
            FakeContentService.Image("hero.image.1", "api/media/1", defaultValue: "images/home/hero-1-house.jpg"),
            new ContentDto.Entry { FieldKey = "hero.title", Type = ContentDto.TextType, Label = "Hero title", Value = "Slow days", DefaultValue = "Slow days" },
        ];
        _contentService.Entries["home:fr"] =
        [
            FakeContentService.Image("hero.logo", "images/home/logo-white.png", isFallback: true),
            FakeContentService.Image("hero.image.1", "api/media/2", defaultValue: "images/home/hero-1-house.jpg"),
        ];
    }

    private static void SwitchTo(IRenderedComponent<ContentManager> cut, string language)
        => cut.FindAll(".language-switcher-btn").Single(b => b.TextContent.Trim() == language).Click();

    [Fact]
    public void ShowOneImageSlotPerImageOfTheHomepage()
    {
        ArrangeHome();

        var cut = Render<ContentManager>();

        cut.FindAll(".cm-image-label").Select(l => l.TextContent).ShouldBe(["hero.logo", "hero.image.1"]);
        cut.Find("#cm-hero-image-1 .media-picker-preview img").GetAttribute("src").ShouldBe("api/media/1");
    }

    [Fact]
    public void ShowTheImagesOfTheSelectedLanguage()
    {
        ArrangeHome();
        var cut = Render<ContentManager>();

        SwitchTo(cut, "FR");

        cut.WaitForAssertion(() => cut.Find("#cm-hero-image-1 .media-picker-preview img").GetAttribute("src").ShouldBe("api/media/2"));
        _contentService.RequestedLanguages.ShouldBe(["en", "fr"]);
    }

    [Fact]
    public void SaveAnUploadedImageForTheSelectedLanguageOnly()
    {
        ArrangeHome();
        var cut = Render<ContentManager>();
        SwitchTo(cut, "FR");

        cut.FindComponents<InputFile>().Single(c => c.Instance.AdditionalAttributes?["id"] is "cm-hero-image-1-file")
            .UploadFiles(InputFileContent.CreateFromBinary(MediaUploadValidatorShould.Jpeg, "terrace.jpg"));

        cut.WaitForAssertion(() => _contentService.Updates.Count.ShouldBe(1));
        var update = _contentService.Updates.Single();
        update.PageKey.ShouldBe("home");
        update.Language.ShouldBe("fr");
        update.Entries.Single().FieldKey.ShouldBe("hero.image.1");
        update.Entries.Single().Value.ShouldBe("api/media/101");
        cut.WaitForAssertion(() => _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("hero.image.1 saved for French."));
        _toasts.Items.Single().Kind.ShouldBe(FeedbackKind.Success);
    }

    [Fact]
    public void MarkTheImagesThatShowTheEnglishOne()
    {
        ArrangeHome();
        var cut = Render<ContentManager>();

        SwitchTo(cut, "FR");

        cut.WaitForAssertion(() => cut.FindAll(".cm-fallback-tag").Count.ShouldBe(1));
        cut.Find("#cm-hero-logo").QuerySelector(".media-picker-clear").ShouldBeNull();
        cut.Find("#cm-hero-image-1 .media-picker-clear").TextContent.Trim().ShouldBe("Use the English image");
    }

    [Fact]
    public void GoBackToTheEnglishImage()
    {
        ArrangeHome();
        var cut = Render<ContentManager>();
        SwitchTo(cut, "FR");

        cut.WaitForAssertion(() => cut.Find("#cm-hero-image-1 .media-picker-clear").Click());

        _contentService.Updates.Single().Entries.Single().Value.ShouldBeEmpty();
        cut.WaitForAssertion(() => cut.FindAll(".cm-fallback-tag").Count.ShouldBe(2));
    }

    [Fact]
    public void OfferTheDefaultImageOnlyForAChangedEnglishImage()
    {
        ArrangeHome();

        var cut = Render<ContentManager>();

        cut.Find("#cm-hero-logo").QuerySelector(".media-picker-clear").ShouldBeNull();
        cut.Find("#cm-hero-image-1 .media-picker-clear").TextContent.Trim().ShouldBe("Use the default image");
    }

    [Fact]
    public void KeepThePlaceholderOnPagesWithoutImageSlotsYet()
    {
        ArrangeHome();
        var cut = Render<ContentManager>();

        cut.FindAll(".cm-tab").Single(t => t.TextContent.Trim() == "Legal").Click();

        cut.FindAll(".cm-image").ShouldBeEmpty();
        cut.Find(".cm-card .cm-muted").TextContent.ShouldContain("upcoming content stories");
    }

    [Fact]
    public void ShowAnInlineAlertWhenThePagesCouldNotBeLoaded()
    {
        _contentService.FailPages = true;

        var cut = Render<ContentManager>();

        cut.Find(".inline-alert.is-error .inline-alert-message").TextContent.ShouldBe("Could not load editable pages.");
        cut.FindAll(".cm-tab").ShouldBeEmpty();
    }

    [Fact]
    public void ShowAnInlineAlertWhenTheImagesCouldNotBeLoaded()
    {
        _contentService.FailPageContent = true;

        var cut = Render<ContentManager>();

        cut.Find(".inline-alert.is-error .inline-alert-message").TextContent
            .ShouldBe("The content of this page could not be loaded, please try again.");
        cut.FindAll(".cm-image").ShouldBeEmpty();
    }

    // ---------- home: texts ----------

    [Fact]
    public void SaveTheHomeTextsOfFrenchOnly()
    {
        foreach (var language in new[] { "en", "fr" })
        {
            var fr = language == "fr";
            _contentService.Entries[$"home:{language}"] =
            [
                FakeContentService.Text("hero.title", fr ? "Journées paisibles" : "Slow days", label: "Hero title"),
                FakeContentService.Text("estate.body", fr ? "Le stazzu." : "The stazzu.", label: "Estate section description"),
            ];
        }
        var cut = Render<ContentManager>();
        SwitchTo(cut, "FR");
        cut.WaitForAssertion(() => cut.Find(".cm-texts"));

        // the description is a paragraph, it gets a textarea
        cut.Find("textarea#cm-text-estate-body").GetAttribute("value").ShouldBe("Le stazzu.");
        cut.Find("#cm-text-hero-title").Input("Un automne entre les vignes");
        cut.Find(".cm-texts").Submit();

        var update = _contentService.Updates.ShouldHaveSingleItem();
        update.PageKey.ShouldBe("home");
        update.Language.ShouldBe("fr");
        update.Entries.ShouldHaveSingleItem().FieldKey.ShouldBe("hero.title");
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("Home texts saved for French.");
        _contentService.Entries["home:en"].Single(e => e.FieldKey == "hero.title").Value.ShouldBe("Slow days");
    }

    // ---------- rooms: photos and texts ----------

    [Fact]
    public void SaveARoomsTextForTheSelectedLanguageOnly()
    {
        foreach (var language in new[] { "en", "it" })
        {
            _contentService.Entries[$"rooms:{language}"] =
            [
                FakeContentService.Image("hero.image", "images/home/hero-2-room.jpg", isFallback: language == "it"),
                FakeContentService.Image("welcome.emblem", "images/logo/emblem.png", isFallback: language == "it"),
                FakeContentService.Text("hero.intro", language == "it" ? "Muri di granito." : "Granite walls.", label: "Rooms hero intro"),
            ];
        }
        var cut = Render<ContentManager>();
        cut.FindAll(".cm-tab").Single(t => t.TextContent.Trim() == "Rooms").Click();
        SwitchTo(cut, "IT");
        cut.WaitForAssertion(() => cut.Find(".cm-texts"));

        cut.FindAll(".cm-image-label").Select(l => l.TextContent).ShouldBe(["hero.image", "welcome.emblem"]);
        cut.Find("textarea#cm-text-hero-intro").Input("Muri di granito e lino.");
        cut.Find(".cm-texts").Submit();

        var update = _contentService.Updates.ShouldHaveSingleItem();
        update.PageKey.ShouldBe("rooms");
        update.Language.ShouldBe("it");
        update.Entries.ShouldHaveSingleItem().Value.ShouldBe("Muri di granito e lino.");
        _contentService.Entries["rooms:en"].Single(e => e.FieldKey == "hero.intro").Value.ShouldBe("Granite walls.");
    }

    // ---------- estate: photos and texts ----------

    // the estate in English and German, a hero photo, two texts of the hero and a paragraph of the story
    private void ArrangeEstate()
    {
        foreach (var language in new[] { "en", "de" })
        {
            var de = language == "de";
            _contentService.Entries[$"estate:{language}"] =
            [
                FakeContentService.Image("hero.image", "images/home/hero-1-house.jpg", isFallback: de),
                FakeContentService.Text("hero.eyebrow", "Stazzu La Vigna di Maria", isFallback: de, label: "Estate hero eyebrow"),
                FakeContentService.Text("hero.title", de ? "Ein ruhiger Aufenthalt" : "A slower stay", label: "Estate hero title"),
                FakeContentService.Text("story.text1", de ? "Das Stazzu ist ein Landhaus." : "The stazzu is a country house.", label: "Story paragraph 1"),
            ];
        }
    }

    private IRenderedComponent<ContentManager> RenderEstate(string language = "EN")
    {
        ArrangeEstate();
        var cut = Render<ContentManager>();
        cut.FindAll(".cm-tab").Single(t => t.TextContent.Trim() == "Estate").Click();
        if (language != "EN")
            SwitchTo(cut, language);
        cut.WaitForAssertion(() => cut.Find(".cm-texts"));
        return cut;
    }

    [Fact]
    public void ShowThePhotosAndTheTextsOfTheEstatePerSection()
    {
        var cut = RenderEstate();

        cut.FindAll(".cm-image-label").Select(l => l.TextContent).ShouldBe(["hero.image"]);
        cut.FindAll(".cm-text-section-title").Select(l => l.TextContent).ShouldBe(["Hero", "Story"]);
        cut.Find("input#cm-text-hero-title").GetAttribute("value").ShouldBe("A slower stay");
        cut.Find("textarea#cm-text-story-text1").GetAttribute("value").ShouldBe("The stazzu is a country house.");
    }

    [Fact]
    public void SaveTheChangedTextForTheSelectedLanguageOnly()
    {
        var cut = RenderEstate("DE");

        cut.Find("#cm-text-hero-title").Input("Langsame Tage in der Gallura");
        cut.Find(".cm-texts").Submit();

        var update = _contentService.Updates.ShouldHaveSingleItem();
        update.PageKey.ShouldBe("estate");
        update.Language.ShouldBe("de");
        var entry = update.Entries.ShouldHaveSingleItem();
        entry.FieldKey.ShouldBe("hero.title");
        entry.Value.ShouldBe("Langsame Tage in der Gallura");
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Success);
        toast.Message.ShouldBe("Estate texts saved for German.");
        _contentService.Entries["estate:en"].Single(e => e.FieldKey == "hero.title").Value.ShouldBe("A slower stay");
    }

    [Fact]
    public void RefuseAnEmptyTextWithoutSendingAnything()
    {
        var cut = RenderEstate();

        cut.Find("#cm-text-hero-title").Input("   ");
        cut.Find(".cm-texts").Submit();

        _contentService.Updates.ShouldBeEmpty();
        cut.Find(".cm-text .help.is-danger").TextContent.ShouldBe("Estate hero title is required.");
        cut.Find("#cm-text-hero-title").ClassList.ShouldContain("is-danger");
        cut.Find(".cm-texts .inline-alert.is-error .inline-alert-message").TextContent
            .ShouldBe("Please fill in every text before saving, nothing was published.");
    }

    [Fact]
    public void ShowTheRefusalOfTheServerUnderItsField()
    {
        _contentService.UpdateAnswer = Ardalis.Result.Result.Invalid(
            new Ardalis.Result.ValidationError("story.text1", "Story paragraph 1 is required."));
        var cut = RenderEstate();

        cut.Find("#cm-text-story-text1").Input("A new story.");
        cut.Find(".cm-texts").Submit();

        cut.Find(".cm-text .help.is-danger").TextContent.ShouldBe("Story paragraph 1 is required.");
        cut.Find(".cm-texts .inline-alert-message").TextContent.ShouldBe("Story paragraph 1 is required.");
        _toasts.Items.ShouldBeEmpty();
    }

    [Fact]
    public void KeepTheSaveButtonDisabledUntilATextChanges()
    {
        var cut = RenderEstate();
        cut.Find(".cm-save").HasAttribute("disabled").ShouldBeTrue();

        cut.Find("#cm-text-hero-title").Input("Slow days");

        cut.Find(".cm-save").HasAttribute("disabled").ShouldBeFalse();
        cut.Find(".cm-changed-tag").TextContent.ShouldBe("Not saved");
    }

    [Fact]
    public void DiscardTheChangedTexts()
    {
        var cut = RenderEstate();
        cut.Find("#cm-text-hero-title").Input("Slow days");

        cut.Find(".cm-discard").Click();

        cut.Find("#cm-text-hero-title").GetAttribute("value").ShouldBe("A slower stay");
        cut.Find(".cm-save").HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public void MarkTheTextsThatShowTheEnglishOne()
    {
        var cut = RenderEstate("DE");

        var fallback = cut.Find(".cm-text .cm-fallback-tag");
        fallback.ParentElement!.QuerySelector("label")!.TextContent.ShouldBe("Estate hero eyebrow");
    }

    [Fact]
    public void AskBeforeLeavingTheUnsavedTexts()
    {
        var cut = RenderEstate();
        cut.Find("#cm-text-hero-title").Input("Slow days");

        SwitchTo(cut, "FR");

        cut.Find(".unsaved-dialog").ShouldNotBeNull();
        cut.Find(".language-switcher-btn.is-active").TextContent.Trim().ShouldBe("EN");
        cut.Find("#cm-text-hero-title").GetAttribute("value").ShouldBe("Slow days");
    }

    // ---------- English image: for English only or for the languages that follow it ----------

    // the English hero photo of the estate, German and Dutch have none of their own and show it
    private IRenderedComponent<ContentManager> RenderEnglishEstateWithFollowers()
    {
        _contentService.Entries["estate:en"] =
        [
            FakeContentService.Image("hero.image", "api/media/1", defaultValue: "images/home/hero-1-house.jpg", followedBy: ["nl", "de"]),
        ];
        var cut = Render<ContentManager>();
        cut.FindAll(".cm-tab").Single(t => t.TextContent.Trim() == "Estate").Click();
        cut.WaitForAssertion(() => cut.Find("#cm-hero-image"));
        return cut;
    }

    // picks the first image of the library for the hero photo
    private static void PickAnImage(IRenderedComponent<ContentManager> cut)
    {
        cut.Find("#cm-hero-image .media-picker-choose").Click();
        cut.FindAll(".media-picker-panel .media-thumb")[0].Click();
        cut.Find(".media-picker-confirm").Click();
    }

    [Fact]
    public void ShowWhichLanguagesFollowAnEnglishImage()
    {
        var cut = RenderEnglishEstateWithFollowers();

        cut.Find("#cm-hero-image").ParentElement!.QuerySelector(".cm-followed")!.TextContent.Trim()
            .ShouldBe("Also shown in Dutch and German.");
    }

    [Fact]
    public void AskWhichLanguagesANewEnglishImageIsFor()
    {
        var cut = RenderEnglishEstateWithFollowers();

        PickAnImage(cut);

        _contentService.Updates.ShouldBeEmpty();
        cut.Find(".cm-scope-title").TextContent.ShouldBe("Change hero.image");
        cut.Find(".cm-scope-all").HasAttribute("checked").ShouldBeTrue();
    }

    [Fact]
    public void ChangeAnImageForEnglishOnly()
    {
        var cut = RenderEnglishEstateWithFollowers();
        PickAnImage(cut);

        cut.Find(".cm-scope-english").Change(true);
        cut.Find(".cm-scope-save").Click();

        var update = _contentService.Updates.ShouldHaveSingleItem();
        update.Language.ShouldBe("en");
        update.EnglishOnly.ShouldBeTrue();
        update.Entries.ShouldHaveSingleItem().FieldKey.ShouldBe("hero.image");
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("hero.image saved for English only.");
        cut.FindAll(".cm-scope").ShouldBeEmpty();
    }

    [Fact]
    public void ChangeAnImageForTheLanguagesThatFollowEnglishByDefault()
    {
        var cut = RenderEnglishEstateWithFollowers();
        PickAnImage(cut);

        cut.Find(".cm-scope-save").Click();

        _contentService.Updates.ShouldHaveSingleItem().EnglishOnly.ShouldBeFalse();
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("hero.image saved for English, Dutch and German.");
    }

    [Fact]
    public void SaveNothingWhenTheChoiceIsCancelled()
    {
        var cut = RenderEnglishEstateWithFollowers();
        PickAnImage(cut);

        cut.Find(".cm-scope-cancel").Click();

        _contentService.Updates.ShouldBeEmpty();
        cut.FindAll(".cm-scope").ShouldBeEmpty();
        cut.Find("#cm-hero-image .media-picker-preview img").GetAttribute("src").ShouldBe("api/media/1");
    }

    [Fact]
    public void AskBeforeGoingBackToTheDefaultImageInEnglish()
    {
        var cut = RenderEnglishEstateWithFollowers();

        cut.Find("#cm-hero-image .media-picker-clear").Click();
        cut.Find(".cm-scope-english").Change(true);
        cut.Find(".cm-scope-save").Click();

        var update = _contentService.Updates.ShouldHaveSingleItem();
        update.EnglishOnly.ShouldBeTrue();
        update.Entries.Single().Value.ShouldBeEmpty();
    }

    // ---------- social media: not a page, the links of the footer ----------

    [Fact]
    public void ShowTheSocialMediaLinksInTheirOwnTabForEveryLanguage()
    {
        var cut = Render<ContentManager>();

        cut.Find(".cm-tab-social").Click();

        cut.Find(".cm-tab.is-active").TextContent.Trim().ShouldBe("Social media");
        cut.Find(".cm-tab-social").QuerySelector("i").ShouldBeNull();
        cut.Find(".cm-tab-title").TextContent.ShouldBe("Social media — All languages");
        cut.Find(".social-manager").ShouldNotBeNull();
        cut.FindAll(".language-switcher-btn").ShouldBeEmpty();
        cut.Find(".cm-shared-tag").TextContent.Trim().ShouldBe("Shared across all languages");
    }

    [Fact]
    public void AskBeforeTheSocialMediaTabReplacesUnsavedTexts()
    {
        var cut = RenderEstate();
        cut.Find("#cm-text-hero-title").Input("Slow days");

        cut.Find(".cm-tab-social").Click();

        cut.Find(".unsaved-dialog").ShouldNotBeNull();
        cut.FindAll(".social-manager").ShouldBeEmpty();
    }

    [Fact]
    public void TranslateTheSavedTextsAfterConfirmation()
    {
        var cut = RenderEstate();

        cut.Find(".cm-translate-btn").Click();
        var dialog = cut.Find(".translate-dialog").TextContent;
        dialog.ShouldContain("English texts of the Estate page");
        dialog.ShouldContain("Dutch, French, German, Italian, Polish");
        cut.Find(".translate-confirm-btn").Click();

        var request = _contentService.Translations.ShouldHaveSingleItem();
        request.PageKey.ShouldBe("estate");
        request.Language.ShouldBe("en");
        cut.WaitForAssertion(() => cut.FindAll(".translate-dialog").ShouldBeEmpty());
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Success);
        toast.Message.ShouldBe("Translated into Dutch, French, German, Italian, Polish.");
    }

    [Fact]
    public void KeepTheTranslationErrorInTheDialog()
    {
        _contentService.TranslateAnswer = Ardalis.Result.Result.Error("The translation service is unavailable, no text was changed.");
        var cut = RenderEstate();

        cut.Find(".cm-translate-btn").Click();
        cut.Find(".translate-confirm-btn").Click();

        cut.Find(".translate-dialog .inline-alert.is-error .inline-alert-message").TextContent
            .ShouldBe("The translation service is unavailable, no text was changed.");
        _toasts.Items.ShouldBeEmpty();
    }

    [Fact]
    public void DisableTranslatingWhileTextsAreNotSaved()
    {
        var cut = RenderEstate();

        cut.Find("#cm-text-hero-title").Input("Slow days");

        cut.Find(".cm-translate-btn").HasAttribute("disabled").ShouldBeTrue();
        cut.Find(".cm-translate-hint").TextContent.ShouldBe("Save your changes first, the translation uses the saved texts.");
    }

    [Fact]
    public void TranslateALanguageEvenWhenSomeTextsStillShowEnglish()
    {
        var cut = RenderEstate("DE");

        cut.Find(".cm-translate-btn").Click();
        cut.Find(".translate-dialog").TextContent.ShouldContain("images and texts that still show English stay as they are.");
        cut.Find(".translate-confirm-btn").Click();

        _contentService.Translations.ShouldHaveSingleItem().Language.ShouldBe("de");
    }

    [Fact]
    public void DisableTranslatingALanguageWithoutTextsOfItsOwn()
    {
        ArrangeEstate();
        _contentService.Entries["estate:de"] = _contentService.Entries["estate:en"]
            .Select(e => FakeContentService.Text(e.FieldKey, e.Value, isFallback: true, label: e.Label))
            .Where(e => e.FieldKey != "hero.image")
            .ToList();
        var cut = Render<ContentManager>();
        cut.FindAll(".cm-tab").Single(t => t.TextContent.Trim() == "Estate").Click();
        SwitchTo(cut, "DE");

        cut.WaitForAssertion(() => cut.Find(".cm-translate-btn").HasAttribute("disabled").ShouldBeTrue());
        cut.Find(".cm-translate-hint").TextContent.ShouldBe("Every German text still shows the English one, save one of its own first.");
    }

    [Fact]
    public void SaveTheChangedTextAndTranslateOnlyThatOne()
    {
        var cut = RenderEstate();

        cut.Find("#cm-text-hero-title").Input("Slow days in Gallura");
        cut.Find(".cm-save-translate").Click();

        var update = _contentService.Updates.ShouldHaveSingleItem();
        update.Language.ShouldBe("en");
        update.Entries.ShouldHaveSingleItem().FieldKey.ShouldBe("hero.title");
        var translation = _contentService.Translations.ShouldHaveSingleItem();
        translation.PageKey.ShouldBe("estate");
        translation.Language.ShouldBe("en");
        translation.FieldKeys.ShouldBe(["hero.title"]);
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Success);
        toast.Message.ShouldBe("Estate texts saved for English and translated into Dutch, French, German, Italian and Polish.");
    }

    [Fact]
    public void KeepTheSavedTextsWhenTheTranslationFails()
    {
        _contentService.TranslateAnswer = Ardalis.Result.Result.Error("The translation service is unavailable, no text was changed.");
        var cut = RenderEstate();

        cut.Find("#cm-text-hero-title").Input("Slow days in Gallura");
        cut.Find(".cm-save-translate").Click();

        _contentService.Updates.ShouldHaveSingleItem();
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Error);
        toast.Message.ShouldBe("Estate texts saved for English, but the translation failed, the other languages are unchanged.");
        cut.Find(".cm-save").HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public void TranslateNothingWhenTheTextsCouldNotBeSaved()
    {
        _contentService.UpdateAnswer = Ardalis.Result.Result.Invalid(
            new Ardalis.Result.ValidationError("hero.title", "Estate hero title is required."));
        var cut = RenderEstate();

        cut.Find("#cm-text-hero-title").Input("Slow days in Gallura");
        cut.Find(".cm-save-translate").Click();

        _contentService.Translations.ShouldBeEmpty();
        _toasts.Items.ShouldBeEmpty();
        cut.Find(".cm-texts .inline-alert-message").TextContent.ShouldBe("Estate hero title is required.");
    }

    [Fact]
    public void KeepSaveAndTranslateDisabledUntilATextChanges()
    {
        var cut = RenderEstate();
        cut.Find(".cm-save-translate").HasAttribute("disabled").ShouldBeTrue();

        cut.Find("#cm-text-hero-title").Input("Slow days");

        cut.Find(".cm-save-translate").HasAttribute("disabled").ShouldBeFalse();
    }
}
