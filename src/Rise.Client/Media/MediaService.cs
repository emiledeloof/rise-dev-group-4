using System.Net.Http.Json;
using Rise.Client.Common;
using Rise.Shared.Media;

namespace Rise.Client.Media;

/// <summary>client side of IMediaService, calls the media endpoints over http</summary>
public class MediaService(HttpClient httpClient) : IMediaService
{
    private const string Url = "/api/media";

    /// <summary>get on the media url</summary>
    public async Task<Result<MediaResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync(Url, ctx);
        return await ResultReader.ReadAsync<MediaResponse.Index>(response, ctx);
    }

    /// <summary>post with the image as base64 in the json body</summary>
    public async Task<Result<MediaResponse.Upload>> UploadAsync(MediaRequest.Upload request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync(Url, request, ctx);
        return await ResultReader.ReadAsync<MediaResponse.Upload>(response, ctx);
    }

    /// <summary>delete on the url of the image</summary>
    public async Task<Result> DeleteAsync(int mediaId, CancellationToken ctx = default)
    {
        var response = await httpClient.DeleteAsync($"{Url}/{mediaId}", ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }
}
