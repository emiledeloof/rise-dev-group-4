using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Media;
using Rise.Domain.SocialLinks;
using Rise.Services.SocialLinks;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Media;
using Rise.Shared.SocialLinks;

namespace Rise.Services.Tests.SocialLinks;

[Collection(DatabaseCollection.Name)]
public class SocialLinkServiceShould(PostgresFixture database) : IAsyncLifetime
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];

    // url of a logo in the media library, set by the arrange of each test
    private string _logo = string.Empty;

    public async Task InitializeAsync()
    {
        await database.ResetAsync();
        var file = new MediaFile("logo.png", "image/png", Png);
        await ArrangeAsync(file);
        _logo = MediaUrls.For(file.Id);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // saves the entities with its own context so the act step cannot reuse tracked objects
    private async Task ArrangeAsync(params object[] entities)
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.AddRange(entities);
        await dbContext.SaveChangesAsync();
    }

    private SocialLinkRequest.Create Create(string name = "Instagram", string url = "https://www.instagram.com/stazzu") => new()
    {
        Name = name,
        Url = url,
        LogoUrl = _logo,
    };

    private async Task<List<SocialLink>> StoredLinksAsync()
    {
        await using var dbContext = database.CreateDbContext();
        return await dbContext.SocialLinks.Where(l => !l.IsDeleted).OrderBy(l => l.Id).ToListAsync();
    }

    [Fact]
    public async Task ListTheLinksInTheOrderTheyWereAddedWithoutTheDeletedOnes()
    {
        await ArrangeAsync(new SocialLink("Instagram", "https://instagram.com/a", _logo));
        await ArrangeAsync(new SocialLink("TikTok", "https://tiktok.com/@a", _logo) { IsDeleted = true });
        await ArrangeAsync(new SocialLink("LinkedIn", "https://linkedin.com/company/a", _logo));

        await using var dbContext = database.CreateDbContext();
        var result = await new SocialLinkService(dbContext).GetIndexAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Links.Select(l => l.Name).ShouldBe(["Instagram", "LinkedIn"]);
        var first = result.Value.Links[0];
        first.Url.ShouldBe("https://instagram.com/a");
        first.LogoUrl.ShouldBe(_logo);
    }

    [Fact]
    public async Task StoreANewLink()
    {
        await using (var dbContext = database.CreateDbContext())
        {
            var result = await new SocialLinkService(dbContext).CreateAsync(Create(name: " Instagram ", url: " https://www.instagram.com/stazzu "));

            result.IsSuccess.ShouldBeTrue();
            result.Value.Id.ShouldBeGreaterThan(0);
        }

        var link = (await StoredLinksAsync()).ShouldHaveSingleItem();
        link.Name.ShouldBe("Instagram");
        link.Url.ShouldBe("https://www.instagram.com/stazzu");
        link.LogoUrl.ShouldBe(_logo);
    }

    [Theory]
    [InlineData("Instagram")]
    [InlineData("instagram")]
    [InlineData(" INSTAGRAM ")]
    public async Task RefuseANameAnotherLinkAlreadyUses(string name)
    {
        await ArrangeAsync(new SocialLink("Instagram", "https://instagram.com/a", _logo));

        await using var dbContext = database.CreateDbContext();
        var result = await new SocialLinkService(dbContext).CreateAsync(Create(name: name));

        result.Status.ShouldBe(ResultStatus.Invalid);
        var error = result.ValidationErrors.ShouldHaveSingleItem();
        error.Identifier.ShouldBe("Name");
        error.ErrorMessage.ShouldBe($"A link named '{name.Trim()}' already exists.");
        (await StoredLinksAsync()).Count.ShouldBe(1);
    }

    [Fact]
    public async Task GiveTheNameOfADeletedLinkAgain()
    {
        await ArrangeAsync(new SocialLink("Instagram", "https://instagram.com/old", _logo) { IsDeleted = true });

        await using var dbContext = database.CreateDbContext();
        var result = await new SocialLinkService(dbContext).CreateAsync(Create());

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task RefuseALogoThatIsNoLongerInTheLibrary()
    {
        await using var dbContext = database.CreateDbContext();
        var request = Create();
        request.LogoUrl = MediaUrls.For(999);

        var result = await new SocialLinkService(dbContext).CreateAsync(request);

        result.Status.ShouldBe(ResultStatus.Invalid);
        var error = result.ValidationErrors.ShouldHaveSingleItem();
        error.Identifier.ShouldBe("LogoUrl");
        error.ErrorMessage.ShouldBe(SocialLinkRequest.LogoNotInLibraryMessage);
        (await StoredLinksAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task RefuseALogoDeletedFromTheLibrary()
    {
        var deleted = new MediaFile("gone.png", "image/png", Png) { IsDeleted = true };
        await ArrangeAsync(deleted);
        await using var dbContext = database.CreateDbContext();
        var request = Create();
        request.LogoUrl = MediaUrls.For(deleted.Id);

        var result = await new SocialLinkService(dbContext).CreateAsync(request);

        result.ValidationErrors.ShouldHaveSingleItem().Identifier.ShouldBe("LogoUrl");
    }

    [Fact]
    public async Task ExplainEveryBrokenRuleAtOnce()
    {
        await ArrangeAsync(new SocialLink("Instagram", "https://instagram.com/a", _logo));
        await using var dbContext = database.CreateDbContext();
        var request = Create();
        request.LogoUrl = MediaUrls.For(999);

        var result = await new SocialLinkService(dbContext).CreateAsync(request);

        result.ValidationErrors.Select(e => e.Identifier).ShouldBe(["Name", "LogoUrl"]);
    }

    [Fact]
    public async Task RefuseMoreLinksThanTheFooterShows()
    {
        for (var i = 1; i <= SocialLinkRequest.MaxLinks; i++)
            await ArrangeAsync(new SocialLink($"Channel {i}", $"https://example.com/{i}", _logo));

        await using var dbContext = database.CreateDbContext();
        var result = await new SocialLinkService(dbContext).CreateAsync(Create());

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(SocialLinkRequest.TooManyLinksMessage);
        (await StoredLinksAsync()).Count.ShouldBe(SocialLinkRequest.MaxLinks);
    }

    [Fact]
    public async Task NotCountTheDeletedLinksInTheLimit()
    {
        for (var i = 1; i <= SocialLinkRequest.MaxLinks; i++)
            await ArrangeAsync(new SocialLink($"Channel {i}", $"https://example.com/{i}", _logo) { IsDeleted = i == 1 });

        await using var dbContext = database.CreateDbContext();
        var result = await new SocialLinkService(dbContext).CreateAsync(Create());

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task ChangeALink()
    {
        var link = new SocialLink("Instagram", "https://instagram.com/a", _logo);
        await ArrangeAsync(link);

        await using (var dbContext = database.CreateDbContext())
        {
            var result = await new SocialLinkService(dbContext).EditAsync(new SocialLinkRequest.Edit
            {
                SocialLinkId = link.Id,
                Name = "LinkedIn",
                Url = "https://www.linkedin.com/company/stazzu",
                LogoUrl = _logo,
            });

            result.IsSuccess.ShouldBeTrue();
        }

        var stored = (await StoredLinksAsync()).ShouldHaveSingleItem();
        stored.Name.ShouldBe("LinkedIn");
        stored.Url.ShouldBe("https://www.linkedin.com/company/stazzu");
    }

    [Fact]
    public async Task KeepItsOwnNameWhenALinkIsChanged()
    {
        var link = new SocialLink("Instagram", "https://instagram.com/a", _logo);
        await ArrangeAsync(link);

        await using var dbContext = database.CreateDbContext();
        var result = await new SocialLinkService(dbContext).EditAsync(new SocialLinkRequest.Edit
        {
            SocialLinkId = link.Id,
            Name = "instagram",
            Url = "https://instagram.com/b",
            LogoUrl = _logo,
        });

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task RefuseToRenameALinkToTheNameOfAnother()
    {
        var instagram = new SocialLink("Instagram", "https://instagram.com/a", _logo);
        await ArrangeAsync(instagram, new SocialLink("LinkedIn", "https://linkedin.com/a", _logo));

        await using (var dbContext = database.CreateDbContext())
        {
            var result = await new SocialLinkService(dbContext).EditAsync(new SocialLinkRequest.Edit
            {
                SocialLinkId = instagram.Id,
                Name = "LinkedIn",
                Url = "https://instagram.com/a",
                LogoUrl = _logo,
            });

            result.Status.ShouldBe(ResultStatus.Invalid);
            result.ValidationErrors.ShouldHaveSingleItem().Identifier.ShouldBe("Name");
        }

        (await StoredLinksAsync()).Select(l => l.Name).ShouldBe(["Instagram", "LinkedIn"]);
    }

    [Fact]
    public async Task AnswerNotFoundWhenAnUnknownLinkIsChanged()
    {
        await using var dbContext = database.CreateDbContext();
        var result = await new SocialLinkService(dbContext).EditAsync(new SocialLinkRequest.Edit
        {
            SocialLinkId = 999,
            Name = "Instagram",
            Url = "https://instagram.com/a",
            LogoUrl = _logo,
        });

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task AnswerNotFoundWhenADeletedLinkIsChanged()
    {
        var link = new SocialLink("Instagram", "https://instagram.com/a", _logo) { IsDeleted = true };
        await ArrangeAsync(link);

        await using var dbContext = database.CreateDbContext();
        var result = await new SocialLinkService(dbContext).EditAsync(new SocialLinkRequest.Edit
        {
            SocialLinkId = link.Id,
            Name = "Instagram",
            Url = "https://instagram.com/b",
            LogoUrl = _logo,
        });

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task DeleteALink()
    {
        var link = new SocialLink("Instagram", "https://instagram.com/a", _logo);
        await ArrangeAsync(link);

        await using (var dbContext = database.CreateDbContext())
            (await new SocialLinkService(dbContext).DeleteAsync(link.Id)).IsSuccess.ShouldBeTrue();

        (await StoredLinksAsync()).ShouldBeEmpty();
        // the trigger keeps the row as a soft delete
        await using var check = database.CreateDbContext();
        (await check.SocialLinks.SingleAsync()).IsDeleted.ShouldBeTrue();
    }

    [Fact]
    public async Task AnswerNotFoundWhenAnUnknownLinkIsDeleted()
    {
        await using var dbContext = database.CreateDbContext();

        var result = await new SocialLinkService(dbContext).DeleteAsync(999);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }
}
