using Microsoft.EntityFrameworkCore;
using Rise.Domain.Content;
using Rise.Domain.Media;
using Rise.Persistence;
using Rise.Shared.Media;

namespace Rise.Services.Media;

/// <summary>
/// list, upload and delete of the images of the media library, admin only
/// </summary>
public class MediaService(ApplicationDbContext dbContext) : IMediaService
{
    /// <summary>
    /// all images that are not deleted, newest first, the bytes stay in the database
    /// </summary>
    public async Task<Result<MediaResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        // ! projection, loading the entities would read every image of the library
        var files = await dbContext.MediaFiles
            .AsNoTracking()
            .Where(m => !m.IsDeleted)
            .OrderByDescending(m => m.CreatedAt)
            .ThenByDescending(m => m.Id)
            .Select(m => new MediaDto.Index
            {
                Id = m.Id,
                FileName = m.FileName,
                ContentType = m.ContentType,
                SizeInBytes = m.SizeInBytes,
                Url = MediaUrls.Prefix + m.Id,
                UploadedAt = m.CreatedAt,
            })
            .ToListAsync(ctx);

        return Result.Success(new MediaResponse.Index { Files = files });
    }

    /// <summary>
    /// stores the image with the type found in its bytes, the name and type of the browser are not trusted
    /// </summary>
    public async Task<Result<MediaResponse.Upload>> UploadAsync(MediaRequest.Upload request, CancellationToken ctx = default)
    {
        var contentType = ImageSignature.DetectContentType(request.Content);
        if (contentType is null)
            return Result.Invalid(new ValidationError(nameof(request.Content), MediaRequest.NotAnImageMessage));

        var file = new MediaFile(request.FileName, contentType, request.Content);
        dbContext.MediaFiles.Add(file);
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Media file {MediaId} uploaded ({ContentType}, {SizeInBytes} bytes)", file.Id, file.ContentType, file.SizeInBytes);

        return Result.Success(new MediaResponse.Upload
        {
            File = new MediaDto.Index
            {
                Id = file.Id,
                FileName = file.FileName,
                ContentType = file.ContentType,
                SizeInBytes = file.SizeInBytes,
                Url = MediaUrls.For(file.Id),
                UploadedAt = file.CreatedAt,
            },
        });
    }

    /// <summary>
    /// deletes the image and its bytes, refused while a room type photo, a page image or a social link logo points to it
    /// </summary>
    public async Task<Result> DeleteAsync(int mediaId, CancellationToken ctx = default)
    {
        var exists = await dbContext.MediaFiles.AnyAsync(m => m.Id == mediaId && !m.IsDeleted, ctx);
        if (!exists)
            return Result.NotFound();

        var url = MediaUrls.For(mediaId);

        var roomTypes = await dbContext.RoomTypePhotos
            .Where(p => !p.IsDeleted && !p.RoomType.IsDeleted && p.Url == url)
            .Select(p => p.RoomType.Name)
            .Distinct()
            .ToListAsync(ctx);
        if (roomTypes.Count > 0)
            return Result.Conflict($"This image is still used by the room type {string.Join(", ", roomTypes.Order())}.");

        var socialLinks = await dbContext.SocialLinks
            .Where(l => !l.IsDeleted && l.LogoUrl == url)
            .Select(l => l.Name)
            .ToListAsync(ctx);
        if (socialLinks.Count > 0)
            return Result.Conflict($"This image is still the logo of the social media link {string.Join(", ", socialLinks.Order())}.");

        var isOnAPage = await dbContext.ContentEntries
            .AnyAsync(c => !c.IsDeleted && c.Type == ContentType.Image && c.Value == url, ctx);
        if (isOnAPage)
            return Result.Conflict("This image is still used on a page of the website.");

        // ! a real delete in the database, on purpose not the soft delete of the trigger:
        // loading the entity would read up to 10 MB of bytes, and a soft deleted row would keep them forever,
        // nothing points to the row, the photo and content fields only hold the url that was checked above
        await dbContext.MediaFiles.Where(m => m.Id == mediaId).ExecuteDeleteAsync(ctx);

        Log.Information("Media file {MediaId} deleted", mediaId);
        return Result.Success();
    }
}
