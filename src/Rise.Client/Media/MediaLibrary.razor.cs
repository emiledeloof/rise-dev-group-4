using Microsoft.AspNetCore.Components;
using Rise.Shared.Media;

namespace Rise.Client.Media;

/// <summary>
/// admin page of the media library, upload, look at and delete the images of the site
/// </summary>
public partial class MediaLibrary
{
    private List<MediaDto.Index>? _files;
    private bool _loadFailed;
    private string? _message;
    private bool _messageIsError;

    [Inject] private IMediaService MediaService { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        var result = await MediaService.GetIndexAsync();
        if (result.IsSuccess)
        {
            _files = result.Value.Files.ToList();
            return;
        }

        _files = [];
        _loadFailed = true;
        ShowError("The media library could not be loaded, please try again.");
    }

    // * newest first, like the list of the server
    private void AddUploaded(MediaDto.Index file)
    {
        _files?.Insert(0, file);
        _message = $"{file.FileName} was added to the library.";
        _messageIsError = false;
    }

    private async Task DeleteAsync(MediaDto.Index file)
    {
        var result = await MediaService.DeleteAsync(file.Id);
        if (!result.IsSuccess)
        {
            // eg conflict, a room type still shows it
            ShowError(result.Errors.FirstOrDefault() ?? "The image could not be deleted, please try again.");
            return;
        }

        _files?.Remove(file);
        _message = $"{file.FileName} was deleted.";
        _messageIsError = false;
    }

    private void ShowError(string message)
    {
        _message = message;
        _messageIsError = true;
    }
}
