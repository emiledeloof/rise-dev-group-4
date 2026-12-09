using Ardalis.Result;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Rise.Client.Common;
using Rise.Client.Components;
using Rise.Shared.Media;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Media;

/// <summary>
/// tests for the image slot of the admin forms, see Components/MediaPicker.razor
/// </summary>
public class MediaPickerShould : BunitContext
{
    private readonly FakeMediaService _mediaService = new();
    private readonly ToastService _toasts = new();
    private string? _value;

    public MediaPickerShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IMediaService>(_mediaService);
        Services.AddSingleton(_toasts);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<MediaPicker> RenderPicker(string? value)
    {
        _value = value;
        return Render<MediaPicker>(p => p
            .Add(x => x.Id, "hero")
            .Add(x => x.Label, "Hero slide 1")
            .Add(x => x.Value, value)
            .Add(x => x.ValueChanged, v => _value = v));
    }

    private static void Drop(IRenderedComponent<MediaPicker> cut, byte[] content, string fileName)
        => cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(content, fileName));

    [Fact]
    public void ShowThePreviewOfTheCurrentImage()
    {
        var cut = RenderPicker("images/home/hero-1-house.jpg");

        cut.Find(".media-picker-preview img").GetAttribute("src").ShouldBe("images/home/hero-1-house.jpg");
        cut.Find(".media-picker-badge").TextContent.ShouldContain("Replace");
    }

    [Fact]
    public void ShowAnEmptySlotWithoutImage()
    {
        var cut = RenderPicker(null);

        cut.Find(".media-picker-empty").TextContent.ShouldContain("Tap or drop an image");
        cut.FindAll(".media-picker-clear").ShouldBeEmpty();
    }

    [Fact]
    public void OpenTheSameFileInputWithTheUploadButton()
    {
        var cut = RenderPicker(null);

        cut.Find(".media-picker-upload").GetAttribute("for").ShouldBe("hero-file");
        cut.Find(".media-picker-preview input[type=file]").Id.ShouldBe("hero-file");
    }

    [Fact]
    public void ReplaceTheImageWithAnUploadedOne()
    {
        var cut = RenderPicker("images/home/hero-1-house.jpg");

        Drop(cut, MediaUploadValidatorShould.Png, "terrace.png");

        cut.WaitForAssertion(() => _value.ShouldBe("api/media/101"));
        _mediaService.Uploads.Single().FileName.ShouldBe("terrace.png");
        _mediaService.IndexCalls.ShouldBe(0);
    }

    [Fact]
    public void KeepTheImageAndExplainWhenTheFileIsNotAnImage()
    {
        var cut = RenderPicker("images/home/hero-1-house.jpg");

        Drop(cut, [.. "%PDF-1.7"u8], "menu.jpg");

        cut.WaitForAssertion(() => cut.Find(".media-picker-error .inline-alert.is-error .inline-alert-message").TextContent.ShouldBe(MediaRequest.NotAnImageMessage));
        _value.ShouldBe("images/home/hero-1-house.jpg");
        _mediaService.Uploads.ShouldBeEmpty();
    }

    [Fact]
    public void NotLoadTheLibraryBeforeItIsOpened()
    {
        RenderPicker(null);

        _mediaService.IndexCalls.ShouldBe(0);
    }

    [Fact]
    public void SaveTheImagePickedInTheLibrary()
    {
        var cut = RenderPicker(null);

        cut.Find(".media-picker-choose").Click();
        cut.Find(".media-picker-confirm").HasAttribute("disabled").ShouldBeTrue();
        cut.FindAll(".media-thumb")[1].Click();
        cut.Find(".media-picker-confirm").Click();

        _value.ShouldBe("api/media/1");
        cut.FindAll(".media-picker-panel").ShouldBeEmpty();
    }

    [Fact]
    public void MarkTheCurrentImageInTheLibrary()
    {
        var cut = RenderPicker("api/media/2");

        cut.Find(".media-picker-choose").Click();

        cut.FindAll(".media-tile")[0].ClassList.ShouldContain("is-selected");
    }

    [Fact]
    public void PickAnImageUploadedInTheLibraryAtOnce()
    {
        var cut = RenderPicker(null);
        cut.Find(".media-picker-choose").Click();

        cut.FindComponents<InputFile>().Single(c => c.Instance.AdditionalAttributes?["id"] is "hero-library-upload")
            .UploadFiles(InputFileContent.CreateFromBinary(MediaUploadValidatorShould.Jpeg, "terrace.jpg"));
        cut.WaitForAssertion(() => cut.FindAll(".media-tile").Count.ShouldBe(3));
        cut.Find(".media-picker-confirm").Click();

        _value.ShouldBe("api/media/101");
    }

    [Fact]
    public void KeepTheImageWhenTheAdminCancels()
    {
        var cut = RenderPicker("api/media/2");

        cut.Find(".media-picker-choose").Click();
        cut.FindAll(".media-thumb")[1].Click();
        cut.Find(".media-picker-cancel").Click();

        _value.ShouldBe("api/media/2");
    }

    [Fact]
    public void DeleteAnImageOfTheLibraryAfterConfirmation()
    {
        var cut = RenderPicker(null);
        cut.Find(".media-picker-choose").Click();

        cut.FindAll(".media-delete")[0].Click();
        cut.Find(".media-confirm-delete").Click();

        _mediaService.Deleted.ShouldBe([2]);
        cut.FindAll(".media-tile").Count.ShouldBe(1);
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("pool.jpg was deleted from the library.");
    }

    [Fact]
    public void CancelTheDeleteInsideTheTile()
    {
        var cut = RenderPicker(null);
        cut.Find(".media-picker-choose").Click();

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
        var cut = RenderPicker(null);
        cut.Find(".media-picker-choose").Click();

        cut.FindAll(".media-delete")[0].Click();
        cut.Find(".media-confirm-delete").Click();

        cut.FindAll(".media-tile").Count.ShouldBe(2);
        cut.Find(".media-picker-message .inline-alert-message").TextContent.ShouldContain("Deluxe Room");
        _toasts.Items.ShouldBeEmpty();
    }

    [Fact]
    public void EmptyTheSlotOnRemove()
    {
        var cut = RenderPicker("api/media/2");

        cut.Find(".media-picker-clear").Click();

        _value.ShouldBeNull();
    }

    [Fact]
    public void LoadTheLibraryAgainAtEveryOpen()
    {
        var cut = RenderPicker(null);
        cut.Find(".media-picker-choose").Click();
        cut.Find(".media-picker-cancel").Click();

        // eg an image uploaded meanwhile in an other slot of the page
        _mediaService.IndexAnswer = Result.Success(new MediaResponse.Index
        {
            Files = [FakeMediaService.File(3, "terrace.jpg"), FakeMediaService.File(2, "pool.jpg"), FakeMediaService.File(1, "garden.jpg")],
        });
        cut.Find(".media-picker-choose").Click();

        _mediaService.IndexCalls.ShouldBe(2);
        cut.FindAll(".media-tile").Count.ShouldBe(3);
    }

    [Fact]
    public void ShowAFailedLoadAsAnErrorAndTryAgainAtTheNextOpen()
    {
        var files = _mediaService.IndexAnswer;
        _mediaService.IndexAnswer = Result.Error();
        var cut = RenderPicker(null);

        cut.Find(".media-picker-choose").Click();

        cut.Find(".inline-alert.is-error .inline-alert-message").TextContent.ShouldBe("The media library could not be loaded, please try again.");
        cut.FindAll(".media-picker-no-files").ShouldBeEmpty();

        _mediaService.IndexAnswer = files;
        cut.Find(".media-picker-cancel").Click();
        cut.Find(".media-picker-choose").Click();

        cut.FindAll(".inline-alert").ShouldBeEmpty();
        cut.FindAll(".media-tile").Count.ShouldBe(2);
    }

    [Fact]
    public void ShowASmallSquareSlotWithShortButtonsWhenCompact()
    {
        var cut = Render<MediaPicker>(p => p
            .Add(x => x.Id, "logo")
            .Add(x => x.Label, "the logo")
            .Add(x => x.Value, "api/media/1")
            .Add(x => x.Compact, true));

        cut.Find("#logo").ClassList.ShouldContain("is-compact");
        cut.Find(".media-picker-upload").TextContent.Trim().ShouldBe("Upload");
        var choose = cut.Find(".media-picker-choose");
        choose.TextContent.Trim().ShouldBe("Library");
        // the short text keeps a full name for a screen reader
        choose.GetAttribute("aria-label").ShouldBe("Choose the logo from the library");
    }

    [Fact]
    public void KeepTheFullSlotByDefault()
    {
        var cut = RenderPicker("api/media/1");

        cut.Find("#hero").ClassList.ShouldNotContain("is-compact");
        cut.Find(".media-picker-upload").TextContent.Trim().ShouldBe("Upload image");
    }
}
