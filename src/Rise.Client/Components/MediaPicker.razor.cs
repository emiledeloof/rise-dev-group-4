using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Rise.Client.Common;
using Rise.Client.Media;
using Rise.Shared.Media;

namespace Rise.Client.Components;

/// <summary>
/// image slot of an admin form, put one wherever the site shows an image the admin can change:
/// a tap or a drop on the image uploads a new one, choose from library reuses an image uploaded before.
/// The value is the url of the image, eg api/media/12, ready to be saved in a photo or content field
/// </summary>
/// <example>
/// <code>
/// &lt;MediaPicker Id="hero-image-1" Label="Hero slide 1" @bind-Value="_form.HeroImage" /&gt;
/// &lt;MediaPicker Id="room-photo-0" Label="Photo 1" @bind-Value="_photos[0]" AllowClear="false" /&gt;
/// </code>
/// </example>
public partial class MediaPicker
{
    // loaded again at every open, an upload or a delete in an other slot is then seen too
    private List<MediaDto.Index>? _files;
    private string? _libraryMessage;
    private string? _selectedUrl;
    private bool _isOpen;

    private bool _isUploading;
    private string? _uploadError;

    [Inject] private IMediaService MediaService { get; set; } = default!;

    [Inject] private ToastService Toasts { get; set; } = default!;

    /// <summary>url of the current image, empty when none, an older path like images/rooms/x.jpg also works</summary>
    [Parameter] public string? Value { get; set; }

    /// <summary>called with the new url after an upload or a pick in the library, or with null after remove</summary>
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>name of the slot, used in the title of the popup and the aria labels, eg Hero slide 1</summary>
    [Parameter] public string Label { get; set; } = "an image";

    /// <summary>id of the slot, unique on the page, also the start of the ids inside it</summary>
    [Parameter] public string Id { get; set; } = "media-picker";

    /// <summary>shows a remove btn that empties the slot, off when the form removes the whole row itself</summary>
    [Parameter] public bool AllowClear { get; set; } = true;

    /// <summary>text of the remove btn, eg Use the English image when the slot falls back on an other one</summary>
    [Parameter] public string ClearText { get; set; } = "Remove";

    /// <summary>a small square slot for a logo or an icon: the whole image in the frame, short btns under it</summary>
    [Parameter] public bool Compact { get; set; }

    /// <summary>extra btns next to upload and choose, eg remove the photo from a list</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private bool HasValue => !string.IsNullOrWhiteSpace(Value);

    private string InputId => $"{Id}-file";

    private string TitleId => $"{Id}-dialog-title";

    // * the new image replaces the current one at once, it also lands in the library for the other slots
    private async Task UploadAsync(InputFileChangeEventArgs e)
    {
        _uploadError = null;
        _isUploading = true;
        try
        {
            var result = await MediaUpload.SendAsync(MediaService, e.File);
            if (result.File is null)
            {
                _uploadError = result.Error;
                return;
            }

            await ValueChanged.InvokeAsync(result.File.Url);
        }
        finally
        {
            _isUploading = false;
        }
    }

    private async Task OpenAsync()
    {
        _selectedUrl = HasValue ? Value : null;
        _libraryMessage = null;
        _files = null;
        _isOpen = true;

        // ! only metadata, no image bytes, so asking again at each open stays cheap
        var result = await MediaService.GetIndexAsync();
        if (result.IsSuccess)
        {
            _files = result.Value.Files.ToList();
        }
        else
        {
            // * _files stays null, a failed load is not shown as an empty library and the next open tries again
            _libraryMessage = result.FirstError("The media library could not be loaded, please try again.");
        }
    }

    private void Close() => _isOpen = false;

    private void Select(MediaDto.Index file) => _selectedUrl = file.Url;

    // * a fresh upload goes on top and is picked at once, the admin only has to confirm
    private void SelectUploaded(MediaDto.Index file)
    {
        (_files ??= []).Insert(0, file);
        _selectedUrl = file.Url;
    }

    private async Task DeleteAsync(MediaDto.Index file)
    {
        _libraryMessage = null;
        var result = await MediaService.DeleteAsync(file.Id);
        if (!result.IsSuccess)
        {
            // eg conflict, a room type or a page still shows it
            _libraryMessage = result.FirstError("The image could not be deleted, please try again.");
            return;
        }

        _files?.Remove(file);
        if (_selectedUrl == file.Url)
            _selectedUrl = null;

        Toasts.Success($"{file.FileName} was deleted from the library.");
    }

    private async Task ConfirmAsync()
    {
        if (_selectedUrl is null)
            return;

        _isOpen = false;
        await ValueChanged.InvokeAsync(_selectedUrl);
    }

    private Task ClearAsync() => ValueChanged.InvokeAsync(null);
}
