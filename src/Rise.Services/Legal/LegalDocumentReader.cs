using Microsoft.EntityFrameworkCore;
using Rise.Persistence;

namespace Rise.Services.Legal;

/// <summary>the bytes of a legal pdf and what the browser needs to show it</summary>
public record LegalDocumentContent(string FileName, byte[] Content, DateTime UploadedAt);

/// <summary>
/// reads a legal pdf for the public pages, only used by the server, the client loads the url
/// </summary>
public class LegalDocumentReader(ApplicationDbContext dbContext)
{
    /// <summary>
    /// the pdf, NotFound when unknown or replaced since
    /// </summary>
    public async Task<Result<LegalDocumentContent>> GetAsync(int legalDocumentId, CancellationToken ctx = default)
    {
        var document = await dbContext.LegalDocuments
            .AsNoTracking()
            .Where(d => d.Id == legalDocumentId && !d.IsDeleted)
            .Select(d => new LegalDocumentContent(d.FileName, d.Content, d.CreatedAt))
            .SingleOrDefaultAsync(ctx);

        return document is null ? Result.NotFound() : Result.Success(document);
    }
}
