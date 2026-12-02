using Ardalis.Result;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Rise.Shared.Identity;
using Rise.Shared.Media;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Media;

/// <summary>
/// tests for the admin media library page, see Media/MediaLibrary.razor
/// </summary>
public class MediaLibraryShould : BunitContext
{
    private readonly FakeMediaService _mediaService = new();

    public MediaLibraryShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IMediaService>(_mediaService);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ShowEveryImageOfTheLibrary()
    {
        var cut = Render<MediaLibrary>();

        var tiles = cut.FindAll(".media-tile");
        tiles.Count.ShouldBe(2);
        tiles[0].QuerySelector("img")!.GetAttribute("src").ShouldBe("api/media/2");
        tiles[0].QuerySelector(".media-name")!.TextContent.ShouldBe("pool.jpg");
        tiles[0].QuerySelector(".media-size")!.TextContent.ShouldBe("850 KB");
    }

    [Fact]
    public void ShowAnEmptyStateWithoutImages()
    {
        _mediaService.IndexAnswer = Result.Success(new MediaResponse.Index { Files = [] });

        var cut = Render<MediaLibrary>();

        cut.Find(".media-empty").TextContent.ShouldContain("No images yet");
    }

    [Fact]
    public void AddAnUploadedImageOnTopOfTheLibrary()
    {
        var cut = Render<MediaLibrary>();

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(
            MediaUploadValidatorShould.Png, "terrace.png", contentType: "image/png"));

        cut.WaitForAssertion(() => cut.FindAll(".media-tile").Count.ShouldBe(3));
        _mediaService.Uploads.Single().Content.ShouldBe(MediaUploadValidatorShould.Png);
        cut.FindAll(".media-name")[0].TextContent.ShouldBe("terrace.png");
        cut.Find(".notification.is-success").TextContent.ShouldContain("terrace.png");
    }

    [Fact]
    public void RefuseAFileThatIsNotAnImageWithoutSendingIt()
    {
        var cut = Render<MediaLibrary>();

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(
            [.. "%PDF-1.7"u8], "menu.jpg", contentType: "image/jpeg"));

        cut.WaitForAssertion(() => cut.Find(".media-upload-error").TextContent
            .ShouldBe($"menu.jpg: {MediaRequest.NotAnImageMessage}"));
        _mediaService.Uploads.ShouldBeEmpty();
        cut.FindAll(".media-tile").Count.ShouldBe(2);
    }

    [Fact]
    public void DeleteAnImageAfterConfirmation()
    {
        var cut = Render<MediaLibrary>();

        cut.FindAll(".media-delete")[0].Click();
        cut.Find(".media-confirm-delete").Click();

        _mediaService.Deleted.ShouldBe([2]);
        cut.FindAll(".media-tile").Count.ShouldBe(1);
    }

    [Fact]
    public void AskTheConfirmationInsideTheTileAndCancelIt()
    {
        var cut = Render<MediaLibrary>();

        cut.FindAll(".media-delete")[0].Click();
        cut.FindAll(".media-tile")[0].QuerySelector(".media-confirm").ShouldNotBeNull();
        cut.Find(".media-confirm-cancel").Click();

        cut.FindAll(".media-confirm").ShouldBeEmpty();
        _mediaService.Deleted.ShouldBeEmpty();
    }

    [Fact]
    public void KeepAnImageTheServerRefusesToDelete()
    {
        _mediaService.DeleteAnswer = Result.Conflict("This image is still used by the room type Deluxe Room.");
        var cut = Render<MediaLibrary>();

        cut.FindAll(".media-delete")[0].Click();
        cut.Find(".media-confirm-delete").Click();

        cut.FindAll(".media-tile").Count.ShouldBe(2);
        cut.Find(".notification.is-danger").TextContent.ShouldContain("Deluxe Room");
    }
}
