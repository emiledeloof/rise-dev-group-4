using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Reviews;
using Rise.Shared.Rooms;
using Rise.Client.I18nText;

namespace Rise.Client.Pages;

/// <summary>
/// landing page, the rooms and reviews come from the api, the photos of the hero and the estate from the content manager
/// </summary>
public partial class Index : ContentPageBase
{

    // photos of the hero slideshow, in order, the css keyframes are made for 5 photos of 6 s each
    private const int SlideSeconds = 6;

    // max nb of room cards, one row of the card grid on big screens
    private const int FeaturedRoomsCount = 3;

    // max nb of review cards, one row of the card grid on big screens
    private const int FeaturedReviewsCount = 3;

    protected override string ContentPage => "home";

    // shown until the content answers and when it cannot be loaded, the same as the defaults of the content manager
    private static readonly string[] DefaultHeroPhotos =
    [
        "images/home/hero-1-house.jpg",
        "images/home/hero-2-room.jpg",
        "images/home/hero-3-sunset.jpg",
        "images/home/hero-4-beach.jpg",
        "images/home/hero-5-coast.jpg",
    ];

    // the house, the garden, the breakfast terrace, a vineyard and the statue of the cave
    private static readonly string[] DefaultEstatePhotos =
    [
        "images/home/estate.jpg",
        "images/home/estate-2.jpg",
        "images/home/estate-3.jpg",
        "images/home/estate-4.jpg",
        "images/home/estate-5.jpg",
    ];

    private const string DefaultHeroLogo = "images/home/logo-white.png";

    // photos of the hero slideshow, in order, the css keyframes are made for 5 photos of 6 s each
    private string[] HeroPhotos => Slots("hero.image", DefaultHeroPhotos);

    // photos of the estate section
    private string[] EstatePhotos => Slots("estate.image", DefaultEstatePhotos);

    private string HeroLogo => Value("hero.logo", DefaultHeroLogo);

    // client RoomService registered in Program.cs, calls the room list endpoint
    [Inject] public required IRoomService RoomService { get; set; }

    // client ReviewService registered in Program.cs, calls the review list endpoint
    [Inject] public required IReviewService ReviewService { get; set; }

    // newest published reviews, empty while loading, when there are none or when they could not be loaded
    private IReadOnlyList<ReviewDto.Summary> _reviews = [];
    private bool _reviewsLoading = true;

    // msg shown instead of the review cards when the api failed, an empty list gets the NoReviewsYet text instead
    private string? _reviewsErrorMessage;

    // rooms of the cards, empty while loading or when they could not be loaded
    private IReadOnlyList<RoomDto.Summary> _rooms = [];

    // nb of rooms in the db, more than the cards means a link to see all rooms
    private int _totalCount;
    private int _totalCapacity;

    // true while the api is still answering
    private bool _isLoading = true;

    // msg shown instead of the cards when there is no room to show
    private string? _errorMessage;

    // more rooms in the db than there are cards
    private bool HasMoreRooms => _totalCount > _rooms.Count;

    /// <summary>
    /// runs when the page opens, loads the texts and photos of the page, the first rooms and the newest reviews
    /// </summary>
    protected override async Task OnInitializedAsync()
    {
        // rooms and reviews are asked first, the page waits for the slowest call only
        var roomsTask = RoomService.GetListAsync(new RoomRequest.List { Take = FeaturedRoomsCount });
        var reviewsTask = ReviewService.GetListAsync(new ReviewRequest.List { Take = FeaturedReviewsCount });

        // texts of the site and of the content manager, the msgs below are in the language of the guest
        await base.OnInitializedAsync();

        ShowRooms(await roomsTask);
        _isLoading = false;

        // an error and an empty list each get their own msg, the empty list in the razor
        var reviews = await reviewsTask;
        if (reviews.IsSuccess)
            _reviews = reviews.Value.Reviews;
        else
            _reviewsErrorMessage = Text["ReviewsCouldNotBeLoaded"];

        _reviewsLoading = false;
    }

    // the room names and descriptions come from the api in the language of the guest, so a new language needs a new call
    protected override async Task OnLanguageChangedAsync()
        => ShowRooms(await RoomService.GetListAsync(new RoomRequest.List { Take = FeaturedRoomsCount }));

    private void ShowRooms(Result<RoomResponse.List> rooms)
    {
        if (rooms.IsSuccess)
        {
            _rooms = rooms.Value.Rooms.ToList();
            _totalCount = rooms.Value.TotalCount;
            _totalCapacity = rooms.Value.TotalCapacity;
        }

        // an empty list gets the same msg as an error, the section never stays blank
        _errorMessage = _rooms.Count == 0 ? Text["RoomsCouldNotBeLoaded"] : null;
    }

    // hero.image.1 to hero.image.5, each slot falls back on its own default, the hero never shows broken images
    private string[] Slots(string prefix, string[] defaults)
        => defaults.Select((fallback, i) => Value($"{prefix}.{i + 1}", fallback)).ToArray();
}
