using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Rise.Client.Components;
using Rise.Shared.Media;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Media;

/// <summary>
/// tests for the photo field that opens the media library, see Components/MediaPicker.razor
/// </summary>
public class MediaPickerShould : BunitContext
{
    private readonly FakeMediaService _mediaService = new();
    private string? _value;

    public MediaPickerShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IMediaService>(_mediaService);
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

    [Fact]
    public void ShowThePreviewOfTheCurrentImage()
    {
        var cut = RenderPicker("images/home/hero-1-house.jpg");

        cut.Find(".media-picker-preview img").GetAttribute("src").ShouldBe("images/home/hero-1-house.jpg");
        cut.Find(".media-picker-choose").TextContent.Trim().ShouldBe("Change image");
    }

    [Fact]
    public void ShowAnEmptyFieldWithoutImage()
    {
        var cut = RenderPicker(null);

        cut.Find(".media-picker-empty").TextContent.ShouldContain("No image");
        cut.FindAll(".media-picker-clear").ShouldBeEmpty();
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
    public void PickAFreshUploadAtOnce()
    {
        var cut = RenderPicker(null);
        cut.Find(".media-picker-choose").Click();

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(
            MediaUploadValidatorShould.Jpeg, "terrace.jpg", contentType: "image/jpeg"));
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
    public void EmptyTheFieldOnRemove()
    {
        var cut = RenderPicker("api/media/2");

        cut.Find(".media-picker-clear").Click();

        _value.ShouldBeNull();
    }
}
