using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Content;
using Rise.Shared.Reviews;
using Rise.Shared.Rooms;
using Rise.Client.I18nText;

namespace Rise.Client.Pages;

/// <summary>
/// landing page, the rooms and reviews come from the api, the photos of the hero and the estate from the content manager
/// </summary>
public partial class Index : LocalizedComponentBase
{

    // photos of the hero slideshow, in order, the css keyframes are made for 5 photos of 6 s each
    private const int SlideSeconds = 6;

    // max nb of room cards, one row of the card grid on big screens
    private const int FeaturedRoomsCount = 3;

    // max nb of review cards, one row of the card grid on big screens
    private const int FeaturedReviewsCount = 3;

    // key of the page in the content manager, its images can be changed per language
    private const string ContentPage = "home";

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

    // client ContentService, the images of the hero and the estate in the language of the guest
    [Inject] public required IContentService ContentService { get; set; }

    // photos of the hero slideshow, in order, the css keyframes are made for 5 photos of 6 s each
    private string[] _heroPhotos = DefaultHeroPhotos;

    // photos of the estate section
    private string[] _estatePhotos = DefaultEstatePhotos;

    private string _heroLogo = DefaultHeroLogo;

    // texts and images of the content manager in the language of the guest, null until they answer
    private ContentDto.PageContent? _content;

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
    /// runs when the page opens, loads the first rooms
    /// </summary>
    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();
        TextProvider.LanguageChanged += ReloadImagesOnLanguageChange;

        // images, rooms and reviews at the same time, the page waits for the slowest one only
        var imagesTask = LoadImagesAsync();

        var reviewsTask = LoadReviewsAsync();
        var result = await RoomService.GetListAsync(new RoomRequest.List { Take = FeaturedRoomsCount });

        if (result.IsSuccess)
        {
            _rooms = result.Value.Rooms.ToList();
            _totalCount = result.Value.TotalCount;
            _totalCapacity = result.Value.TotalCapacity;
        }

        // an empty list gets the same msg as an error, the section never stays blank
        if (_rooms.Count == 0)
            _errorMessage = Text["RoomsCouldNotBeLoaded"];

        _isLoading = false;

        await reviewsTask;
        await imagesTask;
    }

    /// <summary>
    /// loads the newest reviews, an error and an empty list each get their own msg
    /// </summary>
    private async Task LoadReviewsAsync()
    {
        var result = await ReviewService.GetListAsync(new ReviewRequest.List { Take = FeaturedReviewsCount });

        if (result.IsSuccess)
            _reviews = result.Value.Reviews;
        else
            _reviewsErrorMessage = Text["ReviewsCouldNotBeLoaded"];

        _reviewsLoading = false;
    }

    /// <summary>
    /// images of the content manager in the language of the guest, an empty slot keeps the default photo
    /// </summary>
    private async Task LoadImagesAsync()
    {
        var language = await TextProvider.GetCurrentLanguageAsync();
        var result = await ContentService.GetPageAsync(ContentPage, language);

        // ! the texts of the site stay when the content cannot be loaded, never those of an other language
        _content = result.IsSuccess ? result.Value : null;

        // ! the defaults stay when the content cannot be loaded, the hero never shows broken images
        if (!result.IsSuccess)
            return;

        var page = result.Value;
        _heroLogo = page.Get("hero.logo", DefaultHeroLogo);
        _heroPhotos = Slots(page, "hero.image", DefaultHeroPhotos);
        _estatePhotos = Slots(page, "estate.image", DefaultEstatePhotos);
    }

    // hero.image.1 to hero.image.5, each slot falls back on its own default
    private static string[] Slots(ContentDto.PageContent page, string prefix, string[] defaults)
        => defaults
            .Select((fallback, i) => page.Get($"{prefix}.{i + 1}", fallback))
            .Select((url, i) => string.IsNullOrWhiteSpace(url) ? defaults[i] : url)
            .ToArray();

    // text of the content manager, the translation of the site while it loads or when it cannot be loaded
    private string Content(string fieldKey, string textKey)
    {
        var value = _content?.Get(fieldKey);
        return string.IsNullOrWhiteSpace(value) ? Text[textKey] : value;
    }

    // the guest picked an other language, each language can have its own photos
    private void ReloadImagesOnLanguageChange(object? sender, EventArgs e)
        => _ = InvokeAsync(async () =>
        {
            await LoadImagesAsync();
            StateHasChanged();
        });

    public void Dispose() => TextProvider.LanguageChanged -= ReloadImagesOnLanguageChange;
}
