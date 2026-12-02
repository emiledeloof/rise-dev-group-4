using System.Globalization;
using Microsoft.AspNetCore.Components;
using Rise.Shared.Media;

namespace Rise.Client.Components;

/// <summary>
/// grid of the images of the library, the images can be picked, deleted or only shown
/// </summary>
/// <example>
/// <code>
/// &lt;MediaGrid Files="_files" SelectedUrl="@_selectedUrl" OnSelect="Select" OnDelete="DeleteAsync" /&gt;
/// </code>
/// </example>
public partial class MediaGrid
{
    // image whose delete is being confirmed, only one at a time
    private int? _confirmingId;

    // image being deleted, blocks the other delete btns meanwhile
    private int? _deletingId;

    /// <summary>images to show, in this order</summary>
    [Parameter, EditorRequired] public IReadOnlyList<MediaDto.Index> Files { get; set; } = [];

    /// <summary>url of the picked image, its tile gets a check mark</summary>
    [Parameter] public string? SelectedUrl { get; set; }

    /// <summary>called on a click on a thumbnail, the thumbnails are no buttons without it</summary>
    [Parameter] public EventCallback<MediaDto.Index> OnSelect { get; set; }

    /// <summary>called after the admin confirmed the delete, no delete btn without it</summary>
    [Parameter] public EventCallback<MediaDto.Index> OnDelete { get; set; }

    /// <summary>eg 850 KB or 2.4 MB</summary>
    public static string FormatSize(int bytes) => bytes < 1024 * 1024
        ? $"{Math.Max(1, (int)Math.Round(bytes / 1024d))} KB"
        : string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024d * 1024d):0.0} MB");

    private async Task DeleteAsync(MediaDto.Index file)
    {
        if (_deletingId is not null)
            return;

        _deletingId = file.Id;
        try
        {
            await OnDelete.InvokeAsync(file);
        }
        finally
        {
            // back to the trash btn, eg the server refused and the image stays
            _deletingId = null;
            _confirmingId = null;
        }
    }
}
