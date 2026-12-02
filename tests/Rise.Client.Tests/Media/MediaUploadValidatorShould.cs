using Rise.Shared.Media;
using Shouldly;

namespace Rise.Client.Media;

public class MediaUploadValidatorShould
{
    // first bytes of each accepted format, followed by some image data
    public static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];
    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];
    public static readonly byte[] Webp = [.. "RIFF"u8, 0x24, 0x00, 0x00, 0x00, .. "WEBPVP8 "u8];

    public static TheoryData<byte[], string> Images => new()
    {
        { Jpeg, "image/jpeg" },
        { Png, "image/png" },
        { Webp, "image/webp" },
    };

    private static FluentValidation.Results.ValidationResult Validate(string fileName, byte[] content)
        => new MediaRequest.Upload.Validator().Validate(new MediaRequest.Upload { FileName = fileName, Content = content });

    [Theory]
    [MemberData(nameof(Images))]
    public void RecognizeTheAcceptedImages(byte[] content, string contentType)
    {
        ImageSignature.DetectContentType(content).ShouldBe(contentType);
        Validate("photo", content).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void RefuseAPdfEvenWithAnImageName()
    {
        byte[] pdf = [.. "%PDF-1.7"u8];

        var result = Validate("pool.jpg", pdf);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.ErrorMessage == MediaRequest.NotAnImageMessage);
    }

    [Fact]
    public void RefuseAGif()
    {
        byte[] gif = [.. "GIF89a"u8];

        ImageSignature.DetectContentType(gif).ShouldBeNull();
        Validate("anim.gif", gif).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RefuseAnEmptyFile()
    {
        Validate("pool.jpg", []).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RefuseAnImageBiggerThanTenMegabytes()
    {
        var content = new byte[MediaRequest.MaxSizeInBytes + 1];
        Jpeg.CopyTo(content, 0);

        Validate("huge.jpg", content).IsValid.ShouldBeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RefuseAFileWithoutName(string fileName)
    {
        Validate(fileName, Jpeg).IsValid.ShouldBeFalse();
    }
}
