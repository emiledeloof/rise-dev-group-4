using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Client.I18nText;
using Rise.Shared.Content;
using Rise.Shared.Rooms;

namespace Rise.Client.Rooms;

/// <summary>
/// overview of all the rooms, a showcase of the first ones then a list of every room with a link to its detail page
/// </summary>
public partial class Overview : LocalizedComponentBase, IDisposable
{
    // key of the page in the content manager
    private const string ContentPage = "rooms";

    private const string DefaultHeroPhoto = "images/home/hero-2-room.jpg";

    private const string DefaultWelcomeEmblem = "images/logo/emblem.png";

    // max nb of rooms asked to the api, the max of the list validator
    // TODO: paging once the hotel has more than 20 rooms
    private const int MaxRooms = 20;

    // nb of rooms shown in big blocks, the others are only in the list
    private const int MaxFeaturedRooms = 3;

    // nb of photos of the mosaic, the css grid is made for 5
    private const int MaxMosaicPhotos = 5;

    // field of the content manager, eg stay.1, its English texts are shown until the content answers
    private record ExperienceItem(string Icon, string Field, string Title, string Text);

    // what every guest gets, same facts as the estate section of the landing page
    private static readonly ExperienceItem[] ExperienceList =
    [
        new("fa-seedling", "stay.1", "Gardens & vineyards", "2.4 hectares of gardens and two small vineyards right outside your door."),
        new("fa-mountain", "stay.2", "Granite wood", "A wood with granite rocks and caves, where the statue of Mary was found."),
        new("fa-mug-hot", "stay.3", "Breakfast on the terrace", "Start the day slowly on the terrace, among the vines."),
        new("fa-umbrella-beach", "stay.4", "Close to the coast", "The beaches and the coast are a short drive away."),
    ];

    /// <summary>
    /// one photo of the mosaic with the room it belongs to
    /// </summary>
    private record MosaicPhoto(string Url, int RoomId, string RoomName);

    // client RoomService registered in Program.cs, calls the room list endpoint
    [Inject] public required IRoomService RoomService { get; set; }

    [Inject] public required IContentService ContentService { get; set; }

    // texts and photos of the content manager, null until they answer or when they cannot be loaded
    private ContentDto.PageContent? _content;

    // ! a quick switch of language can answer out of order, only the last load is kept
    private int _loadVersion;

    // rooms of the page, empty while loading or when they could not be loaded
    private IReadOnlyList<RoomDto.Summary> _rooms = [];

    // true while the api is still answering
    private bool _isLoading = true;

    // msg shown instead of the rooms when there is no room to show
    private string? _errorMessage;

    // first rooms, shown in big blocks
    private IReadOnlyList<RoomDto.Summary> FeaturedRooms => _rooms.Take(MaxFeaturedRooms).ToList();

    // photos of the mosaic, one photo of each room in turn so every room is shown before a 2nd photo of the same room
    private IReadOnlyList<MosaicPhoto> MosaicPhotos =>
        _rooms
            .SelectMany(r => r.PhotoUrls.Select((url, index) => (Photo: new MosaicPhoto(url, r.Id, r.Name), Index: index)))
            .OrderBy(x => x.Index)
            .Select(x => x.Photo)
            .Take(MaxMosaicPhotos)
            .ToList();

    /// <summary>
    /// runs when the page opens, loads all the rooms
    /// </summary>
    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();
        TextProvider.LanguageChanged += ReloadContentOnLanguageChange;
        await LoadContentAsync();

        var result = await RoomService.GetListAsync(new RoomRequest.List { Take = MaxRooms });

        if (!result.IsSuccess)
        {
            _errorMessage = "Our rooms could not be loaded right now.";
        }
        else
        {
            _rooms = result.Value.Rooms.ToList();

            // no room in the db yet, a msg so the page never stays blank
            if (_rooms.Count == 0)
                _errorMessage = "Our rooms are being prepared, please come back soon.";
        }

        _isLoading = false;
    }

    // ponytail: same content load as the estate page, a shared base once a third public page reads its content
    private async Task LoadContentAsync()
    {
        var version = ++_loadVersion;
        var language = await TextProvider.GetCurrentLanguageAsync();
        var result = await ContentService.GetPageAsync(ContentPage, language);
        if (version != _loadVersion)
            return;

        // ! the texts of the site stay when the content cannot be loaded, the page is never blank
        _content = result.IsSuccess ? result.Value : null;
    }

    // value of the content manager, the fallback while it loads or when the field is empty
    private string Value(string fieldKey, string fallback)
    {
        var value = _content?.Get(fieldKey);
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    // text of the content manager, the translation of the site as fallback
    private string Content(string fieldKey, string textKey) => Value(fieldKey, Text[textKey]);

    // the guest picked an other language, each language has its own texts
    private void ReloadContentOnLanguageChange(object? sender, EventArgs e)
        => _ = InvokeAsync(async () =>
        {
            await LoadContentAsync();
            StateHasChanged();
        });

    public void Dispose() => TextProvider.LanguageChanged -= ReloadContentOnLanguageChange;
}
