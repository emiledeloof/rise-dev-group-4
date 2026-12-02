using Microsoft.AspNetCore.Components.Forms;
using Rise.Shared.Media;

namespace Rise.Client.Media;

/// <summary>the stored image, or the message for the admin when the upload failed</summary>
public record MediaUploadResult(MediaDto.Index? File, string? Error);

/// <summary>
/// checks and sends one file picked by the admin, shared by every place that uploads an image
/// </summary>
public static class MediaUpload
{
    private static readonly MediaRequest.Upload.Validator Validator = new();

    /// <summary>
    /// sends the file when it is a jpg, png or webp image under the limit, nothing is sent otherwise
    /// </summary>
    public static async Task<MediaUploadResult> SendAsync(IMediaService mediaService, IBrowserFile file)
    {
        // ! checked before reading, OpenReadStream throws on a bigger file
        if (file.Size > MediaRequest.MaxSizeInBytes)
            return new(null, MediaRequest.TooBigMessage);

        var request = new MediaRequest.Upload { FileName = file.Name, Content = await ReadAsync(file) };

        // * the same rules as the server, a pdf renamed to .jpg is stopped here with a clear message
        var validation = await Validator.ValidateAsync(request);
        if (!validation.IsValid)
            return new(null, validation.Errors[0].ErrorMessage);

        var result = await mediaService.UploadAsync(request);
        if (!result.IsSuccess)
        {
            return new(null, result.ValidationErrors.FirstOrDefault()?.ErrorMessage
                ?? result.Errors.FirstOrDefault()
                ?? "The image could not be uploaded, please try again.");
        }

        return new(result.Value.File, null);
    }

    private static async Task<byte[]> ReadAsync(IBrowserFile file)
    {
        await using var stream = file.OpenReadStream(MediaRequest.MaxSizeInBytes);
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory);
        return memory.ToArray();
    }
}
