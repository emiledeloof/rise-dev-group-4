using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Content;
using Rise.Domain.Media;
using Rise.Domain.Rooms;
using Rise.Domain.SocialLinks;
using Rise.Services.Tests.Infrastructure;
using Rise.Services.Media;
using Rise.Shared.Media;

namespace Rise.Services.Tests.Media;

[Collection(DatabaseCollection.Name)]
public class MediaServiceShould(PostgresFixture database) : IAsyncLifetime
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // saves the entities with its own context so the act step cannot reuse tracked objects
    private async Task ArrangeAsync(params object[] entities)
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.AddRange(entities);
        await dbContext.SaveChangesAsync();
    }

    [Fact]
    public async Task StoreAnUploadedImageWithTheTypeOfItsBytes()
    {
        MediaDto.Index uploaded;
        await using (var dbContext = database.CreateDbContext())
        {
            // ! the name says jpg, the bytes are a png, the bytes win
            var result = await new MediaService(dbContext).UploadAsync(new MediaRequest.Upload { FileName = "pool.jpg", Content = Png });

            result.IsSuccess.ShouldBeTrue();
            uploaded = result.Value.File;
        }

        uploaded.ContentType.ShouldBe("image/png");
        uploaded.Url.ShouldBe($"api/media/{uploaded.Id}");

        await using var assertContext = database.CreateDbContext();
        var saved = await assertContext.MediaFiles.SingleAsync();
        saved.Content.ShouldBe(Png);
        saved.SizeInBytes.ShouldBe(Png.Length);
    }

    [Fact]
    public async Task StoreNothingWhenTheFileIsNotAnImage()
    {
        await using (var dbContext = database.CreateDbContext())
        {
            var result = await new MediaService(dbContext).UploadAsync(new MediaRequest.Upload { FileName = "menu.jpg", Content = [.. "%PDF-1.7"u8] });

            result.Status.ShouldBe(ResultStatus.Invalid);
            result.ValidationErrors.ShouldContain(e => e.ErrorMessage == MediaRequest.NotAnImageMessage);
        }

        await using var assertContext = database.CreateDbContext();
        (await assertContext.MediaFiles.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task ListTheImagesNewestFirstWithoutTheDeletedOnes()
    {
        var old = new MediaFile("old.jpg", "image/jpeg", Jpeg);
        var deleted = new MediaFile("deleted.jpg", "image/jpeg", Jpeg) { IsDeleted = true };
        var recent = new MediaFile("recent.png", "image/png", Png);
        await ArrangeAsync(old);
        await ArrangeAsync(deleted);
        await ArrangeAsync(recent);

        await using var dbContext = database.CreateDbContext();
        var result = await new MediaService(dbContext).GetIndexAsync();

        result.Value.Files.Select(f => f.FileName).ShouldBe(["recent.png", "old.jpg"]);
        result.Value.Files[0].SizeInBytes.ShouldBe(Png.Length);
        result.Value.Files[0].Url.ShouldBe($"api/media/{recent.Id}");
    }

    [Fact]
    public async Task DeleteAnUnusedImageWithItsBytes()
    {
        var file = new MediaFile("pool.jpg", "image/jpeg", Jpeg);
        await ArrangeAsync(file);

        // the fixture runs the soft delete trigger like the server, the row must still be gone
        await using (var dbContext = database.CreateDbContext())
        {
            var result = await new MediaService(dbContext).DeleteAsync(file.Id);
            result.IsSuccess.ShouldBeTrue();
        }

        await using var assertContext = database.CreateDbContext();
        (await assertContext.MediaFiles.AnyAsync()).ShouldBeFalse();
        (await new MediaFileReader(assertContext).GetAsync(file.Id)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task NotDeleteAnImageShownByARoomType()
    {
        var file = new MediaFile("room.jpg", "image/jpeg", Jpeg);
        await ArrangeAsync(file);
        var deluxe = new RoomType("Deluxe Room");
        deluxe.AddPhoto(MediaUrls.For(file.Id));
        await ArrangeAsync(deluxe);

        await using var dbContext = database.CreateDbContext();
        var result = await new MediaService(dbContext).DeleteAsync(file.Id);

        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.Single().ShouldContain("Deluxe Room");
    }

    [Fact]
    public async Task NotDeleteAnImageShownOnAPage()
    {
        var file = new MediaFile("hero.jpg", "image/jpeg", Jpeg);
        await ArrangeAsync(file);
        await ArrangeAsync(new ContentEntry("home", "hero.image.1", "en", ContentType.Image, MediaUrls.For(file.Id)));

        await using var dbContext = database.CreateDbContext();
        var result = await new MediaService(dbContext).DeleteAsync(file.Id);

        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task NotDeleteTheLogoOfASocialLink()
    {
        var file = new MediaFile("instagram.png", "image/png", Png);
        await ArrangeAsync(file);
        await ArrangeAsync(new SocialLink("Instagram", "https://www.instagram.com/stazzu", MediaUrls.For(file.Id)));

        await using var dbContext = database.CreateDbContext();
        var result = await new MediaService(dbContext).DeleteAsync(file.Id);

        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.ShouldHaveSingleItem().ShouldBe("This image is still the logo of the social media link Instagram.");
    }

    [Fact]
    public async Task DeleteTheLogoOfADeletedSocialLink()
    {
        var file = new MediaFile("tiktok.png", "image/png", Png);
        await ArrangeAsync(file);
        await ArrangeAsync(new SocialLink("TikTok", "https://www.tiktok.com/@stazzu", MediaUrls.For(file.Id)) { IsDeleted = true });

        await using var dbContext = database.CreateDbContext();
        var result = await new MediaService(dbContext).DeleteAsync(file.Id);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task AnswerNotFoundForAnUnknownImage()
    {
        await using var dbContext = database.CreateDbContext();

        (await new MediaService(dbContext).DeleteAsync(999)).Status.ShouldBe(ResultStatus.NotFound);
        (await new MediaFileReader(dbContext).GetAsync(999)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReadTheBytesOfAnImageForTheBrowser()
    {
        var file = new MediaFile("pool.jpg", "image/jpeg", Jpeg);
        await ArrangeAsync(file);

        await using var dbContext = database.CreateDbContext();
        var result = await new MediaFileReader(dbContext).GetAsync(file.Id);

        result.Value.ContentType.ShouldBe("image/jpeg");
        result.Value.Content.ShouldBe(Jpeg);
    }
}
