using Microsoft.AspNetCore.Components;
using Radzen;
using Rise.Client.Common;
using Rise.Client.I18nText;

namespace Rise.Client.Components;

/// <summary>
/// shows one photo at a time with previous and next arrows, eg the photos of a room on the home
/// </summary>
public partial class PhotoCarousel : LocalizedComponentBase
{
    [Inject] private DialogService DialogService { get; set; } = default!;

    /// <summary>
    /// paths of the photos, in order, eg images/rooms/standard-room-1.jpg
    /// </summary>
    [Parameter, EditorRequired] public IReadOnlyList<string> Photos { get; set; } = [];

    /// <summary>
    /// short description of what the photos show, eg the room name
    /// </summary>
    [Parameter] public string Alt { get; set; } = string.Empty;

    /// <summary>
    /// when true a click on the photo opens it large in a dialog, eg on the room detail
    /// </summary>
    [Parameter] public bool Zoomable { get; set; }

    // position of the photo on screen in Photos, starts on the 1st one
    private int _index;

    private bool HasSeveralPhotos => Photos.Count > 1;

    /// <summary>
    /// alt text with the position, eg Deluxe Room, photo 2 of 5
    /// </summary>
    internal static string PhotoAlt(AppText text, string alt, int index, int count) => string.Format(text["PhotoNumberOf"], alt, index + 1, count);

    // the arrows, dots and zoom button are read out in the guest language
    protected override Task OnInitializedAsync() => LoadTextAsync();

    // shows the photos large, starting on the clicked one, the slider follows the photo shown last
    private async Task OpenAsync(int index)
    {
        var result = await DialogService.OpenAsync<PhotoLightbox>(Alt,
            new Dictionary<string, object?>
            {
                [nameof(PhotoLightbox.Photos)] = Photos,
                [nameof(PhotoLightbox.Alt)] = Alt,
                [nameof(PhotoLightbox.StartIndex)] = index,
            },
            new DialogOptions
            {
                ShowTitle = false,
                Width = "100%",
                Height = "100%",
                CssClass = "photo-lightbox",
                CloseDialogOnEsc = true,
                CloseDialogOnOverlayClick = true,
            });

        if (result is int shownIndex)
        {
            _index = shownIndex;
        }
    }
}
