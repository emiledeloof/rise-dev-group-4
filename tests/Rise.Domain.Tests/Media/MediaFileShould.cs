using Rise.Domain.Media;

namespace Rise.Domain.Tests.Media;

public class MediaFileShould
{
    private static readonly byte[] Bytes = [0xFF, 0xD8, 0xFF, 0xE0];

    [Fact]
    public void KeepTheImageAndItsSize()
    {
        var file = new MediaFile("pool.jpg", "image/jpeg", Bytes);

        file.FileName.ShouldBe("pool.jpg");
        file.ContentType.ShouldBe("image/jpeg");
        file.Content.ShouldBe(Bytes);
        file.SizeInBytes.ShouldBe(4);
    }

    [Theory]
    [InlineData(@"C:\fakepath\pool.jpg")]
    [InlineData("photos/2026/pool.jpg")]
    [InlineData("  pool.jpg  ")]
    public void KeepOnlyTheNameOfTheFile(string fileName)
    {
        var file = new MediaFile(fileName, "image/jpeg", Bytes);

        file.FileName.ShouldBe("pool.jpg");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("photos/")]
    public void RefuseAnEmptyFileName(string fileName)
    {
        Action act = () => new MediaFile(fileName, "image/jpeg", Bytes);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void RefuseATooLongFileName()
    {
        Action act = () => new MediaFile(new string('a', MediaFile.FileNameMaxLength) + ".jpg", "image/jpeg", Bytes);

        act.ShouldThrow<ArgumentException>();
    }

    [Theory]
    [InlineData("image/jpeg")]
    [InlineData("image/png")]
    [InlineData("IMAGE/WEBP")]
    public void AcceptTheWebImageFormats(string contentType)
    {
        var file = new MediaFile("pool", contentType, Bytes);

        file.ContentType.ShouldBe(contentType.ToLowerInvariant());
    }

    [Theory]
    [InlineData("application/pdf")]
    [InlineData("image/gif")]
    [InlineData("image/svg+xml")]
    [InlineData("")]
    public void RefuseAnOtherContentType(string contentType)
    {
        Action act = () => new MediaFile("pool.jpg", contentType, Bytes);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void RefuseAnEmptyFile()
    {
        Action act = () => new MediaFile("pool.jpg", "image/jpeg", []);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void RefuseAFileBiggerThanTheLimit()
    {
        Action act = () => new MediaFile("pool.jpg", "image/jpeg", new byte[MediaFile.MaxSizeInBytes + 1]);

        act.ShouldThrow<ArgumentException>();
    }
}
