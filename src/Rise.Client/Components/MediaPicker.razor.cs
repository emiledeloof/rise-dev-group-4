using Microsoft.AspNetCore.Components;
using Rise.Shared.Media;

namespace Rise.Client.Components;

/// <summary>
/// photo field of an admin form, the admin picks an image of the media library or uploads a new one,
/// the value is the url of the image, eg api/media/12, ready to be saved in a photo or content field
/// </summary>
/// <example>
/// <code>
/// &lt;MediaPicker Id="hero-image-1" Label="Hero slide 1" @bind-Value="_form.HeroImage" /&gt;
/// &lt;MediaPicker Id="room-photo-0" Label="Photo 1" @bind-Value="_photos[0]" AllowClear="false" /&gt;
/// </code>
/// </example>
public partial class MediaPicker
{
    // null until the popup is opened for the first time, the library is loaded once per picker
    private List<MediaDto.Index>? _files;
    private string? _loadError;
    private string? _selectedUrl;
    private bool _isOpen;

    [Inject] private IMediaService MediaService { get; set; } = default!;

    /// <summary>url of the current image, empty when none, an older path like images/rooms/x.jpg also works</summary>
    [Parameter] public string? Value { get; set; }

    /// <summary>called with the new url after the admin picked an image, or with null after remove</summary>
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>name of the field, used in the title of the popup and the aria labels, eg Hero slide 1</summary>
    [Parameter] public string Label { get; set; } = "an image";

    /// <summary>id of the field, unique on the page, also the start of the ids inside it</summary>
    [Parameter] public string Id { get; set; } = "media-picker";

    /// <summary>shows a remove btn that empties the field, off when the form removes the whole row itself</summary>
    [Parameter] public bool AllowClear { get; set; } = true;

    /// <summary>extra btns next to choose, eg remove the photo from a list</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private bool HasValue => !string.IsNullOrWhiteSpace(Value);

    private string TitleId => $"{Id}-dialog-title";

    private async Task OpenAsync()
    {
        _selectedUrl = HasValue ? Value : null;
        _isOpen = true;

        if (_files is not null)
            return;

        var result = await MediaService.GetIndexAsync();
        if (result.IsSuccess)
        {
            _files = result.Value.Files.ToList();
        }
        else
        {
            _files = [];
            _loadError = "The media library could not be loaded, please try again.";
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

    private async Task ConfirmAsync()
    {
        if (_selectedUrl is null)
            return;

        _isOpen = false;
        await ValueChanged.InvokeAsync(_selectedUrl);
    }

    private Task ClearAsync() => ValueChanged.InvokeAsync(null);
}
