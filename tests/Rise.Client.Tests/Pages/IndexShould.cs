using Ardalis.Result;
using Radzen;
using Rise.Client.Components;
using Rise.Client.Reviews;
using Rise.Client.Search;
using Rise.Client.Tests.Content;
using Rise.Shared.Content;
using Rise.Shared.Reviews;
using Rise.Shared.Rooms;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Pages;

/// <summary>
/// These tests are written entirely in C#.
/// Learn more at https://bunit.dev/docs/getting-started/writing-tests.html#creating-basic-tests-in-cs-files
/// </summary>
public class IndexShould : BunitContext
{
    // fake api, the page gets it instead of the real RoomService
    private readonly FakeRoomService _roomService = new();
    private readonly FakeReviewService _reviewService = new();
    private readonly FakeContentService _contentService = new();

    public IndexShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IRoomService>(_roomService);
        Services.AddSingleton<IReviewService>(_reviewService);
        Services.AddSingleton<IContentService>(_contentService);
        // the photo carousel is a radzen component, it opens the large photos in a radzen dialog
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    // shortcut to build a card room, only the fields a test cares about
    private static RoomDto.Summary Room(int id, string? description = "A room.", decimal? fromPrice = 100m) => new()
    {
        Id = id,
        Name = $"Room {id}",
        Description = description,
        MaxGuests = 2,
        FromPrice = fromPrice,
    };

    /// <summary>
    /// the hero shows the title of the mockup, it replaced the hello world of the template
    /// </summary>
    [Fact]
    public void ShowTheHeroTitle()
    {
        // Arrange
        var cut = Render<Index>();

        // Assert
        cut.Find("h1").TextContent.ShouldBe("Slow days among vines and granite");
    }

    /// <summary>
    /// the texts saved in the content manager replace those of the site, an empty one keeps the site text
    /// </summary>
    [Fact]
    public void ShowTheTextsOfTheContentManager()
    {
        _contentService.Entries["home:en"] =
        [
            FakeContentService.Text("hero.title", "Autumn among the vines"),
            FakeContentService.Text("estate.body", "Harvest season at the stazzu."),
            FakeContentService.Text("reviews.title", " "),
        ];

        var cut = Render<Index>();

        cut.Find("h1").TextContent.ShouldBe("Autumn among the vines");
        cut.Find(".estate-text p").TextContent.ShouldBe("Harvest season at the stazzu.");
        cut.FindAll("h2").Select(h => h.TextContent).ShouldContain("What our guests say");
    }

    /// <summary>
    /// the hero holds the shared search bar, so the guest can search a stay from the home
    /// </summary>
    [Fact]
    public void ShowTheSearchBar()
    {
        // Arrange
        var cut = Render<Index>();

        // Assert, one search bar inside the hero
        cut.FindAll(".hero .search-bar").Count.ShouldBe(1);
    }

    /// <summary>
    /// each room card links to the detail page of its own room, not to the room list
    /// </summary>
    [Fact]
    public void LinkEachRoomCardToItsDetailPage()
    {
        // Arrange
        var cut = Render<Index>();

        // Assert, the ids of the rooms of the fake in order
        cut.FindAll(".room-card .home-link")
            .Select(a => a.GetAttribute("href"))
            .ShouldBe(["rooms/1", "rooms/2", "rooms/3"]);
    }

    /// <summary>
    /// the cards show the name, short text and from price of the rooms of the api
    /// </summary>
    [Fact]
    public void ShowTheRoomsFromTheApi()
    {
        // Arrange
        var cut = Render<Index>();

        // Assert
        cut.FindAll(".room-card h3").Select(h => h.TextContent)
            .ShouldBe(["Standard Room", "Deluxe Room", "Deluxe Room with bathtub"]);
        cut.FindAll(".room-card-description")[0].TextContent.ShouldBe("Cosy room with a view on the vines.");
        cut.FindAll(".room-card-price")[0].TextContent.ShouldContain("from €133 per night");
    }

    /// <summary>
    /// the page asks the api for at most 3 rooms, one row of cards
    /// </summary>
    [Fact]
    public void AskForAtMostThreeRooms()
    {
        // Act
        Render<Index>();

        // Assert
        _roomService.ListRequests.Single().Take.ShouldBe(3);
    }

    /// <summary>
    /// the db has more rooms than the cards, a link leads to the others
    /// </summary>
    [Fact]
    public void ShowSeeAllRoomsWhenMoreRoomsExist()
    {
        // Arrange
        _roomService.ListAnswer = Result.Success(new RoomResponse.List { Rooms = [Room(1), Room(2), Room(3)], TotalCount = 5 });

        // Act
        var cut = Render<Index>();

        // Assert
        cut.FindAll(".rooms-all").Count.ShouldBe(1);
    }

    /// <summary>
    /// all the rooms are already on the cards, no link to see more
    /// </summary>
    [Fact]
    public void HideSeeAllRoomsWhenAllRoomsAreShown()
    {
        // Act, the default fake has 3 rooms and a total of 3
        var cut = Render<Index>();

        // Assert
        cut.FindAll(".rooms-all").ShouldBeEmpty();
    }

    /// <summary>
    /// a room without a description gets no empty text line
    /// </summary>
    [Fact]
    public void HideTheDescriptionWhenARoomHasNone()
    {
        // Arrange
        _roomService.ListAnswer = Result.Success(new RoomResponse.List { Rooms = [Room(1, description: null)], TotalCount = 1 });

        // Act
        var cut = Render<Index>();

        // Assert
        cut.FindAll(".room-card-description").ShouldBeEmpty();
    }

    /// <summary>
    /// a room without a rate shows no price instead of €0
    /// </summary>
    [Fact]
    public void HideThePriceWhenARoomHasNoRate()
    {
        // Arrange
        _roomService.ListAnswer = Result.Success(new RoomResponse.List { Rooms = [Room(1, fromPrice: null)], TotalCount = 1 });

        // Act
        var cut = Render<Index>();

        // Assert
        cut.FindAll(".room-card-price").ShouldBeEmpty();
    }

    /// <summary>
    /// the api failed, a msg replaces the cards and the rest of the page still shows
    /// </summary>
    [Fact]
    public void ShowAMessageWhenTheRoomsCannotBeLoaded()
    {
        // Arrange
        _roomService.ListAnswer = Result.Error("The server answered 500.");

        // Act
        var cut = Render<Index>();

        // Assert
        cut.FindAll(".room-card").ShouldBeEmpty();
        cut.Find(".rooms-empty").TextContent.ShouldContain("Our rooms could not be loaded right now.");
        cut.Find("h1").TextContent.ShouldBe("Slow days among vines and granite");
    }

    /// <summary>
    /// a click on a photo of the estate shows it large
    /// </summary>
    [Fact]
    public void OpenTheEstatePhotoLarge()
    {
        // Arrange, the large photos open in a radzen dialog, outside of the page markup
        Type? openedDialog = null;
        Services.GetRequiredService<DialogService>().OnOpen += (_, type, _, _) => openedDialog = type;
        var cut = Render<Index>();

        // Act
        cut.Find(".estate-photo .carousel-zoom").Click();

        // Assert
        openedDialog.ShouldBe(typeof(PhotoLightbox));
    }

    /// <summary>
    /// the photos of the room cards stay a plain slider, the detail page has the large photos
    /// </summary>
    [Fact]
    public void NotOpenTheRoomCardPhotosLarge()
    {
        // Act
        var cut = Render<Index>();

        // Assert
        cut.FindAll(".room-card .carousel-zoom").ShouldBeEmpty();
    }

    /// <summary>
    /// the review cards show the reviews of the api, no static ones anymore
    /// </summary>
    [Fact]
    public void ShowTheReviewsFromTheApi()
    {
        // Act
        var cut = Render<Index>();

        // Assert
        cut.FindAll(".review-card .review-author-name").Select(x => x.TextContent)
            .ShouldBe(["Guest 1", "Guest 2", "Guest 3"]);
        cut.FindAll(".review-card.is-compact").Count.ShouldBe(3);
    }

    /// <summary>
    /// the page asks the api for the 3 newest reviews, one row of cards
    /// </summary>
    [Fact]
    public void AskForTheThreeNewestReviews()
    {
        // Act
        Render<Index>();

        // Assert
        var request = _reviewService.Requests.Single();
        request.Skip.ShouldBe(0);
        request.Take.ShouldBe(3);
    }

    /// <summary>
    /// no published reviews, a msg instead of the cards and no link to an empty page
    /// </summary>
    [Fact]
    public void ShowAnEmptyStateWhenThereAreNoReviews()
    {
        // Arrange
        _reviewService.AllReviews = [];

        // Act
        var cut = Render<Index>();

        // Assert
        cut.FindAll(".review-card").ShouldBeEmpty();
        cut.Find(".reviews-empty").TextContent.ShouldBe("No guest reviews have been published yet.");
        cut.FindAll(".review-all").ShouldBeEmpty();
    }

    /// <summary>
    /// the api failed, an error msg that is not the empty state, the rest of the page still shows
    /// </summary>
    [Fact]
    public void ShowAMessageWhenTheReviewsCannotBeLoaded()
    {
        // Arrange
        _reviewService.Error = "The server answered 500.";

        // Act
        var cut = Render<Index>();

        // Assert
        cut.FindAll(".review-card").ShouldBeEmpty();
        cut.Find(".reviews-empty").TextContent.ShouldBe("Our guest reviews could not be loaded right now.");
        cut.FindAll(".room-card").Count.ShouldBe(3);
    }

    /// <summary>
    /// the link under the cards leads to the reviews page of the site
    /// </summary>
    [Fact]
    public void LinkToTheReviewsPage()
    {
        // Act
        var cut = Render<Index>();

        // Assert
        cut.Find(".review-all").GetAttribute("href").ShouldBe("reviews");
    }

    /// <summary>
    /// without content the hero and the estate keep the photos shipped with the site
    /// </summary>
    [Fact]
    public void ShowTheDefaultPhotosWithoutContent()
    {
        var cut = Render<Index>();

        cut.Find(".hero-logo").GetAttribute("src").ShouldBe("images/home/logo-white.png");
        cut.FindAll(".hero-slide").Select(s => s.GetAttribute("src")).ShouldBe([
            "images/home/hero-1-house.jpg",
            "images/home/hero-2-room.jpg",
            "images/home/hero-3-sunset.jpg",
            "images/home/hero-4-beach.jpg",
            "images/home/hero-5-coast.jpg",
        ]);
    }

    /// <summary>
    /// the photos picked in the content manager replace the default ones, slot by slot
    /// </summary>
    [Fact]
    public void ShowThePhotosOfTheContentManager()
    {
        _contentService.Entries["home:en"] =
        [
            FakeContentService.Image("hero.logo", "api/media/7"),
            FakeContentService.Image("hero.image.2", "api/media/8"),
            FakeContentService.Image("estate.image.1", "api/media/9"),
        ];

        var cut = Render<Index>();

        cut.Find(".hero-logo").GetAttribute("src").ShouldBe("api/media/7");
        var slides = cut.FindAll(".hero-slide").Select(s => s.GetAttribute("src")).ToList();
        slides[0].ShouldBe("images/home/hero-1-house.jpg");
        slides[1].ShouldBe("api/media/8");
        cut.Find(".estate-photo img").GetAttribute("src").ShouldBe("api/media/9");
    }

    /// <summary>
    /// each language has its own photos, they load again when the guest picks an other language
    /// </summary>
    [Fact]
    public void ShowThePhotosOfTheLanguageOfTheGuest()
    {
        _contentService.Entries["home:en"] = [FakeContentService.Image("hero.image.1", "api/media/1")];
        _contentService.Entries["home:fr"] = [FakeContentService.Image("hero.image.1", "api/media/2")];
        var cut = Render<Index>();
        cut.FindAll(".hero-slide")[0].GetAttribute("src").ShouldBe("api/media/1");

        var texts = (TestAppTextProvider)Services.GetRequiredService<Common.IAppTextProvider>();
        texts.Language = "fr";
        texts.RaiseLanguageChanged();

        cut.WaitForAssertion(() => cut.FindAll(".hero-slide")[0].GetAttribute("src").ShouldBe("api/media/2"));
        _contentService.RequestedLanguages.ShouldBe(["en", "fr"]);
    }

    /// <summary>
    /// a server error keeps the default photos, the hero never shows broken images
    /// </summary>
    [Fact]
    public void KeepTheDefaultPhotosWhenTheContentCannotBeLoaded()
    {
        _contentService.FailPageContent = true;

        var cut = Render<Index>();

        cut.FindAll(".hero-slide")[0].GetAttribute("src").ShouldBe("images/home/hero-1-house.jpg");
    }
}
