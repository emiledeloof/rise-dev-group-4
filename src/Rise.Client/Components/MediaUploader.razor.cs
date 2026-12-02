using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Rise.Shared.Media;

namespace Rise.Client.Components;

/// <summary>
/// uploads the images picked by the admin to the media library, one after the other
/// </summary>
/// <example>
/// <code>
/// &lt;MediaUploader OnUploaded="file =&gt; _files.Insert(0, file)" /&gt;
/// </code>
/// </example>
public partial class MediaUploader
{
    /// <summary>most files handled in one pick, more is refused before anything is read</summary>
    public const int MaxFilesAtOnce = 20;

    private static readonly MediaRequest.Upload.Validator Validator = new();

    private readonly List<string> _errors = [];
    private bool _isUploading;

    [Inject] private IMediaService MediaService { get; set; } = default!;

    /// <summary>called for every image the server stored, in the order of the pick</summary>
    [Parameter] public EventCallback<MediaDto.Index> OnUploaded { get; set; }

    /// <summary>id of the file input, unique on the page when several uploaders are shown</summary>
    [Parameter] public string InputId { get; set; } = "media-upload";

    private async Task UploadAsync(InputFileChangeEventArgs e)
    {
        _errors.Clear();

        if (e.FileCount > MaxFilesAtOnce)
        {
            _errors.Add($"Upload at most {MaxFilesAtOnce} images at a time.");
            return;
        }

        _isUploading = true;
        try
        {
            foreach (var file in e.GetMultipleFiles(MaxFilesAtOnce))
            {
                var error = await UploadOneAsync(file);
                if (error is not null)
                    _errors.Add($"{file.Name}: {error}");
            }
        }
        finally
        {
            _isUploading = false;
        }
    }

    // null when stored, else the message for the admin, nothing is sent when the file is not an image
    private async Task<string?> UploadOneAsync(IBrowserFile file)
    {
        // ! checked before reading, OpenReadStream throws on a bigger file
        if (file.Size > MediaRequest.MaxSizeInBytes)
            return MediaRequest.TooBigMessage;

        var request = new MediaRequest.Upload { FileName = file.Name, Content = await ReadAsync(file) };

        // * the same rules as the server, a pdf renamed to .jpg is stopped here with a clear message
        var validation = await Validator.ValidateAsync(request);
        if (!validation.IsValid)
            return validation.Errors[0].ErrorMessage;

        var result = await MediaService.UploadAsync(request);
        if (!result.IsSuccess)
        {
            return result.ValidationErrors.FirstOrDefault()?.ErrorMessage
                ?? result.Errors.FirstOrDefault()
                ?? "The image could not be uploaded, please try again.";
        }

        await OnUploaded.InvokeAsync(result.Value.File);
        return null;
    }

    private static async Task<byte[]> ReadAsync(IBrowserFile file)
    {
        await using var stream = file.OpenReadStream(MediaRequest.MaxSizeInBytes);
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory);
        return memory.ToArray();
    }
}
