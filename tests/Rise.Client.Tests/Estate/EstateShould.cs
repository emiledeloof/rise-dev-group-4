using Radzen;
using Rise.Client.Common;
using Rise.Client.Tests.Content;
using Rise.Shared.Content;
using Shouldly;

namespace Rise.Client.Estate;

/// <summary>
/// the public estate page, its texts and photos come from the content manager
/// </summary>
public class EstateShould : BunitContext
{
    private readonly FakeContentService _contentService = new();

    public EstateShould()
    {
        Services.AddSingleton<IContentService>(_contentService);
        // the photo carousel is a radzen component, it opens the large photos in a radzen dialog
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ShowTheTextsOfTheContentManager()
    {
        _contentService.Entries["estate:en"] =
        [
            FakeContentService.Text("hero.title", "Quiet days in Gallura"),
            FakeContentService.Text("story.text1", "A new story."),
            FakeContentService.Text("highlights.2.title", "The rose garden"),
            FakeContentService.Text("places.4.text", "A slow train through the hills."),
        ];

        var cut = Render<Estate>();

        cut.Find("h1").TextContent.ShouldBe("Quiet days in Gallura");
        cut.Find(".estate-story-copy").TextContent.ShouldContain("A new story.");
        cut.FindAll(".estate-highlight h3")[1].TextContent.ShouldBe("The rose garden");
        cut.FindAll(".estate-place p")[3].TextContent.ShouldBe("A slow train through the hills.");
    }

    [Fact]
    public void ShowThePhotosOfTheContentManager()
    {
        _contentService.Entries["estate:en"] =
        [
            FakeContentService.Image("hero.image", "api/media/3"),
            FakeContentService.Image("gallery.image.1", "api/media/4"),
        ];

        var cut = Render<Estate>();

        cut.Find(".estate-hero-photo").GetAttribute("src").ShouldBe("api/media/3");
        cut.Find(".carousel-photo").GetAttribute("src").ShouldBe("api/media/4");
    }

    [Fact]
    public void ShowTheTextsOfTheLanguageOfTheGuest()
    {
        _contentService.Entries["estate:en"] = [FakeContentService.Text("hero.title", "Quiet days in Gallura")];
        _contentService.Entries["estate:de"] = [FakeContentService.Text("hero.title", "Ruhige Tage in der Gallura")];
        var cut = Render<Estate>();
        cut.Find("h1").TextContent.ShouldBe("Quiet days in Gallura");

        var texts = (TestAppTextProvider)Services.GetRequiredService<IAppTextProvider>();
        texts.Language = "de";
        texts.RaiseLanguageChanged();

        cut.WaitForAssertion(() => cut.Find("h1").TextContent.ShouldBe("Ruhige Tage in der Gallura"));
        _contentService.RequestedLanguages.ShouldBe(["en", "de"]);
    }

    [Fact]
    public void KeepTheTextsAndPhotosOfTheSiteWhenTheContentCannotBeLoaded()
    {
        _contentService.FailPageContent = true;

        var cut = Render<Estate>();

        cut.Find("h1").TextContent.ShouldBe("A slower stay in the heart of Gallura");
        cut.Find(".estate-hero-eyebrow").TextContent.ShouldBe("Stazzu La Vigna di Maria");
        cut.Find(".estate-hero-photo").GetAttribute("src").ShouldBe("images/home/hero-1-house.jpg");
        cut.Find(".carousel-photo").GetAttribute("src").ShouldBe("images/home/estate.jpg");
    }
}
