using Ardalis.Result;
using Rise.Shared.Media;

namespace Rise.Client.Media;

/// <summary>
/// in memory IMediaService for the component tests, every answer can be replaced by a test
/// </summary>
public class FakeMediaService : IMediaService
{
    public static MediaDto.Index File(int id, string fileName) => new()
    {
        Id = id,
        FileName = fileName,
        ContentType = "image/jpeg",
        SizeInBytes = 850 * 1024,
        Url = MediaUrls.For(id),
        UploadedAt = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc),
    };

    public Result<MediaResponse.Index> IndexAnswer { get; set; } = Result.Success(new MediaResponse.Index
    {
        Files = [File(2, "pool.jpg"), File(1, "garden.jpg")],
    });

    public Result DeleteAnswer { get; set; } = Result.Success();

    /// <summary>every upload that reached the fake</summary>
    public List<MediaRequest.Upload> Uploads { get; } = [];

    /// <summary>ids of the deleted images</summary>
    public List<int> Deleted { get; } = [];

    public int IndexCalls { get; private set; }

    public Task<Result<MediaResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        IndexCalls++;
        return Task.FromResult(IndexAnswer);
    }

    public Task<Result<MediaResponse.Upload>> UploadAsync(MediaRequest.Upload request, CancellationToken ctx = default)
    {
        Uploads.Add(request);
        var file = File(100 + Uploads.Count, request.FileName);
        return Task.FromResult(Result.Success(new MediaResponse.Upload { File = file }));
    }

    public Task<Result> DeleteAsync(int mediaId, CancellationToken ctx = default)
    {
        Deleted.Add(mediaId);
        return Task.FromResult(DeleteAnswer);
    }
}
