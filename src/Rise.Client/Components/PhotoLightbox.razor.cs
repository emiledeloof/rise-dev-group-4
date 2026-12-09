using Microsoft.AspNetCore.Components;
using Radzen;
using Rise.Client.Common;
using Rise.Client.I18nText;

namespace Rise.Client.Components;

/// <summary>
/// shows the photos of a <see cref="PhotoCarousel"/> large in a radzen dialog, eg on the room detail
/// </summary>
public partial class PhotoLightbox : LocalizedComponentBase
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
    /// position of the photo shown first, the one on screen in the carousel
    /// </summary>
    [Parameter] public int StartIndex { get; set; }

    // position of the photo on screen in Photos
    private int _index;

    protected override async Task OnInitializedAsync()
    {
        _index = StartIndex;
        await LoadTextAsync();
    }

    // closes the dialog with the photo on screen, so the carousel behind can show it too
    private void Close() => DialogService.Close(_index);
}
