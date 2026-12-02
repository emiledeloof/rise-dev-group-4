using Radzen;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Components;

/// <summary>
/// tests for the <see cref="PhotoCarousel"/> of the home room cards
/// each test follows 3 steps, arrange to prepare, act to do the action, assert to check the result
/// </summary>
public class PhotoCarouselShould : BunitContext
{
    /// <summary>
    /// sets up the xunit logger like the other client tests, and the radzen services of the carousel
    /// </summary>
    public PhotoCarouselShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddRadzenComponents();
        // the radzen carousel scrolls to the photo with js
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    // renders the carousel with the given photos for the deluxe room
    private IRenderedComponent<PhotoCarousel> RenderCarousel(params string[] photos) =>
        Render<PhotoCarousel>(p => p
            .Add(x => x.Photos, photos)
            .Add(x => x.Alt, "Deluxe Room"));

    // renders the carousel of the room detail, where a click on the photo opens it large
    private IRenderedComponent<PhotoCarousel> RenderZoomableCarousel(params string[] photos) =>
        Render<PhotoCarousel>(p => p
            .Add(x => x.Photos, photos)
            .Add(x => x.Alt, "Deluxe Room")
            .Add(x => x.Zoomable, true));

    // the photo on screen, radzen makes the other slides inert
    private static AngleSharp.Dom.IElement CurrentPhoto(IRenderedComponent<PhotoCarousel> cut) =>
        cut.Find(".rz-carousel-item:not([inert]) .carousel-photo");

    /// <summary>
    /// the 1st photo is shown first, with its position in the alt text
    /// </summary>
    [Fact]
    public void ShowTheFirstPhotoFirst()
    {
        // arrange and act
        var cut = RenderCarousel("a.jpg", "b.jpg", "c.jpg");

        // assert
        CurrentPhoto(cut).GetAttribute("src").ShouldBe("a.jpg");
        CurrentPhoto(cut).GetAttribute("alt").ShouldBe("Deluxe Room, photo 1 of 3");
    }

    /// <summary>
    /// the next arrow shows the next photo
    /// </summary>
    [Fact]
    public void ShowTheNextPhoto()
    {
        // arrange
        var cut = RenderCarousel("a.jpg", "b.jpg", "c.jpg");

        // act
        cut.Find(".rz-carousel-next").Click();

        // assert
        CurrentPhoto(cut).GetAttribute("src").ShouldBe("b.jpg");
    }

    /// <summary>
    /// next on the last photo goes back to the 1st one
    /// </summary>
    [Fact]
    public void GoBackToTheFirstPhotoAfterTheLastOne()
    {
        // arrange
        var cut = RenderCarousel("a.jpg", "b.jpg");

        // act
        cut.Find(".rz-carousel-next").Click();
        cut.Find(".rz-carousel-next").Click();

        // assert
        CurrentPhoto(cut).GetAttribute("src").ShouldBe("a.jpg");
    }

    /// <summary>
    /// previous on the 1st photo goes to the last one
    /// </summary>
    [Fact]
    public void GoToTheLastPhotoBeforeTheFirstOne()
    {
        // arrange
        var cut = RenderCarousel("a.jpg", "b.jpg", "c.jpg");

        // act
        cut.Find(".rz-carousel-prev").Click();

        // assert
        CurrentPhoto(cut).GetAttribute("src").ShouldBe("c.jpg");
    }

    /// <summary>
    /// one dot per photo, the one of the photo on screen is active
    /// </summary>
    [Fact]
    public void ShowOneDotPerPhoto()
    {
        // arrange
        var cut = RenderCarousel("a.jpg", "b.jpg", "c.jpg");

        // act
        cut.Find(".rz-carousel-next").Click();

        // assert
        var dots = cut.FindAll(".rz-carousel-pager-button");
        dots.Count.ShouldBe(3);
        dots[1].ClassList.ShouldContain("rz-state-active");
    }

    /// <summary>
    /// a click on a dot shows its photo
    /// </summary>
    [Fact]
    public void ShowThePhotoOfTheClickedDot()
    {
        // arrange
        var cut = RenderCarousel("a.jpg", "b.jpg", "c.jpg");

        // act
        cut.FindAll(".rz-carousel-pager-button")[2].Click();

        // assert
        CurrentPhoto(cut).GetAttribute("src").ShouldBe("c.jpg");
    }

    /// <summary>
    /// a single photo needs no arrows and no dots
    /// </summary>
    [Fact]
    public void HideTheArrowsWithOnePhoto()
    {
        // arrange and act
        var cut = RenderCarousel("a.jpg");

        // assert
        cut.FindAll(".rz-carousel-prev, .rz-carousel-next").ShouldBeEmpty();
        cut.FindAll(".rz-carousel-pager-button").ShouldBeEmpty();
    }

    /// <summary>
    /// no photos renders nothing instead of crashing
    /// </summary>
    [Fact]
    public void RenderNothingWithoutPhotos()
    {
        // arrange and act
        var cut = RenderCarousel();

        // assert
        cut.FindAll(".carousel").ShouldBeEmpty();
    }

    /// <summary>
    /// the home cards have no large photos, the photo is not a btn
    /// </summary>
    [Fact]
    public void NotOpenThePhotoLargeWhenNotZoomable()
    {
        // arrange and act
        var cut = RenderCarousel("a.jpg", "b.jpg");

        // assert
        cut.FindAll(".carousel-zoom").ShouldBeEmpty();
    }

    /// <summary>
    /// a click on the photo opens the photos large in a dialog, starting on the clicked one
    /// </summary>
    [Fact]
    public void OpenTheLightboxOnTheClickedPhoto()
    {
        // arrange
        Type? openedDialog = null;
        IDictionary<string, object?>? parameters = null;
        Services.GetRequiredService<DialogService>().OnOpen += (_, type, p, _) =>
        {
            openedDialog = type;
            parameters = p;
        };
        var cut = RenderZoomableCarousel("a.jpg", "b.jpg", "c.jpg");
        cut.Find(".rz-carousel-next").Click();

        // act
        cut.Find(".rz-carousel-item:not([inert]) .carousel-zoom").Click();

        // assert
        openedDialog.ShouldBe(typeof(PhotoLightbox));
        parameters!["StartIndex"].ShouldBe(1);
        parameters["Alt"].ShouldBe("Deluxe Room");
    }

    /// <summary>
    /// after the dialog the slider shows the photo that was large last
    /// </summary>
    [Fact]
    public void ShowThePhotoOfTheLightboxAfterClosingIt()
    {
        // arrange
        var dialogService = Services.GetRequiredService<DialogService>();
        var cut = RenderZoomableCarousel("a.jpg", "b.jpg", "c.jpg");
        cut.Find(".carousel-zoom").Click();

        // act, the lightbox was on the 3rd photo
        cut.InvokeAsync(() => dialogService.Close(2));

        // assert
        CurrentPhoto(cut).GetAttribute("src").ShouldBe("c.jpg");
    }
}
