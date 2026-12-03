using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Rise.Client.Media;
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
                var result = await MediaUpload.SendAsync(MediaService, file);
                if (result.File is not null)
                    await OnUploaded.InvokeAsync(result.File);
                else
                    _errors.Add($"{file.Name}: {result.Error}");
            }
        }
        finally
        {
            _isUploading = false;
        }
    }
}
