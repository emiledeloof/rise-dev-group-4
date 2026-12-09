using Microsoft.EntityFrameworkCore;
using Rise.Domain.SocialLinks;
using Rise.Persistence;
using Rise.Shared.SocialLinks;

namespace Rise.Services.SocialLinks;

/// <summary>
/// the social media links of the footer, read by everyone, changed by the admin in the content manager
/// </summary>
public class SocialLinkService(ApplicationDbContext dbContext) : ISocialLinkService
{
    /// <summary>
    /// every link that is not deleted, in the order they were added
    /// </summary>
    public async Task<Result<SocialLinkResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        var links = await dbContext.SocialLinks
            .AsNoTracking()
            .Where(l => !l.IsDeleted)
            .OrderBy(l => l.CreatedAt)
            .ThenBy(l => l.Id)
            .Select(l => new SocialLinkDto.Index
            {
                Id = l.Id,
                Name = l.Name,
                Url = l.Url,
                LogoUrl = l.LogoUrl,
            })
            .ToListAsync(ctx);

        return Result.Success(new SocialLinkResponse.Index { Links = links });
    }

    /// <summary>
    /// adds a link at the end of the footer, refused when the footer is full, the name is taken or the logo is gone
    /// </summary>
    public async Task<Result<SocialLinkResponse.Create>> CreateAsync(SocialLinkRequest.Create request, CancellationToken ctx = default)
    {
        var count = await dbContext.SocialLinks.CountAsync(l => !l.IsDeleted, ctx);
        if (count >= SocialLinkRequest.MaxLinks)
            return Result.Invalid(new ValidationError(string.Empty, SocialLinkRequest.TooManyLinksMessage));

        var errors = await CheckAsync(request, null, ctx);
        if (errors.Count > 0)
            return Result.Invalid(errors);

        var link = new SocialLink(request.Name, request.Url, request.LogoUrl);
        dbContext.SocialLinks.Add(link);
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Social link {SocialLinkId} created ({Name})", link.Id, link.Name);

        return Result.Success(new SocialLinkResponse.Create { Id = link.Id });
    }

    /// <summary>
    /// changes the name, link and logo, the footer shows the change at once
    /// </summary>
    public async Task<Result> EditAsync(SocialLinkRequest.Edit request, CancellationToken ctx = default)
    {
        // ! tracked on purpose, entity framework must follow the link to save the changes
        var link = await dbContext.SocialLinks
            .FirstOrDefaultAsync(l => l.Id == request.SocialLinkId && !l.IsDeleted, ctx);

        if (link is null)
            return Result.NotFound($"Social media link with id '{request.SocialLinkId}' was not found.");

        // the link itself keeps its name, only the other links count
        var errors = await CheckAsync(request, link.Id, ctx);
        if (errors.Count > 0)
            return Result.Invalid(errors);

        link.Name = request.Name;
        link.Url = request.Url;
        link.LogoUrl = request.LogoUrl;
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Social link {SocialLinkId} updated", link.Id);

        return Result.Success();
    }

    /// <summary>
    /// removes the link from the footer
    /// </summary>
    public async Task<Result> DeleteAsync(int socialLinkId, CancellationToken ctx = default)
    {
        var link = await dbContext.SocialLinks
            .FirstOrDefaultAsync(l => l.Id == socialLinkId && !l.IsDeleted, ctx);

        if (link is null)
            return Result.NotFound($"Social media link with id '{socialLinkId}' was not found.");

        // * the before save trigger turns this remove into a soft delete, the name is free again
        dbContext.SocialLinks.Remove(link);
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Social link {SocialLinkId} deleted", socialLinkId);

        return Result.Success();
    }

    /// <summary>
    /// the rules the validator can't check: a name no other link uses and a logo still in the media library
    /// each error names its field, so the form shows it under the right input
    /// </summary>
    private async Task<List<ValidationError>> CheckAsync(SocialLinkRequest.Form form, int? ignoredId, CancellationToken ctx)
    {
        var errors = new List<ValidationError>();

        // ? postgres compares strings with case, so both sides go to lower case
        var lowerName = form.Name.Trim().ToLower();
        var isTaken = await dbContext.SocialLinks.AnyAsync(l =>
            !l.IsDeleted && l.Id != ignoredId && l.Name.ToLower() == lowerName, ctx);
        if (isTaken)
            errors.Add(new ValidationError(nameof(form.Name), SocialLinkRequest.NameTakenMessage(form.Name)));

        // ! the image may have been deleted from the library while the form was open
        var mediaId = SocialLinkRequest.MediaId(form.LogoUrl);
        var logoExists = mediaId is not null
            && await dbContext.MediaFiles.AnyAsync(m => m.Id == mediaId && !m.IsDeleted, ctx);
        if (!logoExists)
            errors.Add(new ValidationError(nameof(form.LogoUrl), SocialLinkRequest.LogoNotInLibraryMessage));

        return errors;
    }
}
