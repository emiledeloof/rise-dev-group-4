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

        cut.FindAll(".cm-tab").Select(t => t.TextContent.Trim()).ShouldBe(["Home", "Estate", "Legal"]);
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

        cut.FindAll(".cm-tab")[1].Click();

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
            .ShouldBe("The images of this page could not be loaded, please try again.");
        cut.FindAll(".cm-image").ShouldBeEmpty();
    }
}
