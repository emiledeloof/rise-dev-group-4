using Microsoft.EntityFrameworkCore;
using Rise.Persistence;

namespace Rise.Services.Media;

/// <summary>the bytes of an image and what the browser needs to show it</summary>
public record MediaFileContent(string FileName, string ContentType, byte[] Content, DateTime UploadedAt);

/// <summary>
/// reads an image of the library for the public pages, only used by the server, the client loads the url
/// </summary>
public class MediaFileReader(ApplicationDbContext dbContext)
{
    /// <summary>
    /// the image, NotFound when unknown or deleted
    /// </summary>
    public async Task<Result<MediaFileContent>> GetAsync(int mediaId, CancellationToken ctx = default)
    {
        var file = await dbContext.MediaFiles
            .AsNoTracking()
            .Where(m => m.Id == mediaId && !m.IsDeleted)
            .Select(m => new MediaFileContent(m.FileName, m.ContentType, m.Content, m.CreatedAt))
            .SingleOrDefaultAsync(ctx);

        return file is null ? Result.NotFound() : Result.Success(file);
    }
}
