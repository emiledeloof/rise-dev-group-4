using Radzen;
using Radzen.Blazor;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Components;

/// <summary>
/// tests for the <see cref="PhotoLightbox"/>, the large photos of the room detail and the estate
/// each test follows 3 steps, arrange to prepare, act to do the action, assert to check the result
/// </summary>
public class PhotoLightboxShould : BunitContext
{
    /// <summary>
    /// sets up the xunit logger like the other client tests, and the radzen services of the dialog
    /// </summary>
    public PhotoLightboxShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddRadzenComponents();
        // the radzen carousel scrolls to the photo with js
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    // renders the lightbox of the deluxe room, opened on the given photo
    private IRenderedComponent<PhotoLightbox> RenderLightbox(int startIndex, params string[] photos) =>
        Render<PhotoLightbox>(p => p
            .Add(x => x.Photos, photos)
            .Add(x => x.Alt, "Deluxe Room")
            .Add(x => x.StartIndex, startIndex));

    // src of the photo on screen, radzen makes the other slides inert
    private static string CurrentPhoto(IRenderedComponent<PhotoLightbox> cut) =>
        cut.Find(".rz-carousel-item:not([inert]) .lightbox-photo").GetAttribute("src")!;

    /// <summary>
    /// the lightbox starts on the photo that was clicked, with its position in the counter
    /// </summary>
    [Fact]
    public void StartOnTheClickedPhoto()
    {
        // arrange and act
        var cut = RenderLightbox(1, "a.jpg", "b.jpg", "c.jpg");

        // assert
        CurrentPhoto(cut).ShouldBe("b.jpg");
        cut.Find(".lightbox-counter").TextContent.ShouldBe("2 / 3");
    }

    /// <summary>
    /// the arrows switch the photo and the counter follows
    /// </summary>
    [Fact]
    public void ShowTheNextPhoto()
    {
        // arrange
        var cut = RenderLightbox(0, "a.jpg", "b.jpg", "c.jpg");

        // act
        cut.Find(".rz-carousel-next").Click();

        // assert
        CurrentPhoto(cut).ShouldBe("b.jpg");
        cut.Find(".lightbox-counter").TextContent.ShouldBe("2 / 3");
    }

    /// <summary>
    /// a single photo needs no arrows
    /// </summary>
    [Fact]
    public void HideTheArrowsWithOnePhoto()
    {
        // arrange and act
        var cut = RenderLightbox(0, "a.jpg");

        // assert
        cut.FindAll(".rz-carousel-prev, .rz-carousel-next").ShouldBeEmpty();
    }

    /// <summary>
    /// the close btn closes the dialog with the photo on screen, so the slider behind can show it
    /// </summary>
    [Fact]
    public void CloseWithThePhotoOnScreen()
    {
        // arrange, opened in the radzen dialog host like PhotoCarousel does
        var dialogService = Services.GetRequiredService<DialogService>();
        object? closedWith = null;
        dialogService.OnClose += result => closedWith = result;
        var host = Render<RadzenComponents>();
        // not awaited, the task ends when the dialog closes
        _ = host.InvokeAsync(() => dialogService.OpenAsync<PhotoLightbox>("Deluxe Room",
            new Dictionary<string, object?>
            {
                [nameof(PhotoLightbox.Photos)] = new[] { "a.jpg", "b.jpg", "c.jpg" },
                [nameof(PhotoLightbox.Alt)] = "Deluxe Room",
            }));
        host.WaitForElement(".lightbox .rz-carousel-prev").Click();

        // act
        host.Find(".lightbox-close").Click();

        // assert
        closedWith.ShouldBe(2);
    }
}
