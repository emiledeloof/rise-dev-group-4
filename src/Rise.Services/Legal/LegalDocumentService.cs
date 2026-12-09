using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rise.Domain.Legal;
using Rise.Persistence;
using Rise.Shared.Common;
using Rise.Shared.Legal;
using DomainKind = Rise.Domain.Legal.LegalDocumentKind;
using SharedKind = Rise.Shared.Legal.LegalDocumentKind;

namespace Rise.Services.Legal;

/// <summary>
/// the pdfs of the privacy statement and the general terms, read by everyone, changed by the admin in the content manager
/// </summary>
public class LegalDocumentService(ApplicationDbContext dbContext) : ILegalDocumentService
{
    /// <summary>message when two admins upload the same version at the same moment</summary>
    public const string UploadedMeanwhileMessage = "Another PDF was uploaded for this document at the same time, reload the page and try again.";

    /// <summary>
    /// every live pdf without its bytes, per text the main version first, then the translations in the order of the languages
    /// </summary>
    public async Task<Result<LegalDocumentResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        // ! the bytes stay in the database, only the columns of the list are read
        var rows = await dbContext.LegalDocuments
            .AsNoTracking()
            .Where(d => !d.IsDeleted)
            .Select(d => new { d.Id, d.Kind, d.Language, d.FileName, d.SizeInBytes, d.CreatedAt })
            .ToListAsync(ctx);

        // * the kind is stored as text and the order of the languages is not the alphabet, so both are done here
        var ordered = rows
            .Select(d => new LegalDocumentDto.Version
            {
                Id = d.Id,
                Kind = (SharedKind)d.Kind,
                Language = d.Language,
                FileName = d.FileName,
                SizeInBytes = d.SizeInBytes,
                UploadedAt = d.CreatedAt,
                Url = LegalDocumentUrls.For(d.Id),
            })
            .OrderBy(v => v.Kind)
            .ThenBy(v => v.Language is null ? -1 : LanguageOrder(v.Language))
            .ToList();

        return Result.Success(new LegalDocumentResponse.Index { Versions = ordered });
    }

    // place of the language in the list of the site, eg en 0 and pl 5
    private static int LanguageOrder(string language)
    {
        for (var i = 0; i < Languages.Supported.Count; i++)
        {
            if (Languages.Supported[i] == language)
                return i;
        }

        return Languages.Supported.Count;
    }

    /// <summary>
    /// stores the pdf as the new version of its text and language, the previous one is deleted in the same transaction
    /// </summary>
    public async Task<Result<LegalDocumentResponse.Upload>> UploadAsync(LegalDocumentRequest.Upload request, CancellationToken ctx = default)
    {
        // ! the endpoint validates too, this guards every other caller of the service
        if (!LegalDocumentRequest.IsPdf(request.Content))
            return Result.Invalid(new ValidationError(nameof(request.Content), LegalDocumentRequest.NotAPdfMessage));
        if (request.Content.Length > LegalDocumentRequest.MaxSizeInBytes)
            return Result.Invalid(new ValidationError(nameof(request.Content), LegalDocumentRequest.TooBigMessage));

        var kind = (DomainKind)request.Kind;
        LegalDocument document;
        try
        {
            document = new LegalDocument(kind, request.Language, request.FileName, request.Content);
        }
        catch (ArgumentException e)
        {
            // ! the endpoint validator stops these first, any other caller gets a 400 and never a 500
            return Result.Invalid(new ValidationError(e.ParamName ?? string.Empty, "This PDF cannot be stored, check its name, language and size."));
        }

        try
        {
            // * the old version goes before the new one comes in, in one transaction, so the unique index never sees two
            // ! ExecuteDelete skips the soft delete trigger on purpose: a replaced pdf has no use and would keep up to 10 MB per version
            await using var transaction = await dbContext.Database.BeginTransactionAsync(ctx);
            await dbContext.LegalDocuments
                .Where(d => d.Kind == kind && d.Language == document.Language)
                .ExecuteDeleteAsync(ctx);

            dbContext.LegalDocuments.Add(document);
            await dbContext.SaveChangesAsync(ctx);
            await transaction.CommitAsync(ctx);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Result.Conflict(UploadedMeanwhileMessage);
        }

        Log.Information("Legal document {LegalDocumentId} uploaded ({Kind}, {Language})", document.Id, kind, document.Language ?? "main");

        return Result.Success(new LegalDocumentResponse.Upload
        {
            Version = new LegalDocumentDto.Version
            {
                Id = document.Id,
                Kind = request.Kind,
                Language = document.Language,
                FileName = document.FileName,
                SizeInBytes = document.SizeInBytes,
                UploadedAt = document.CreatedAt,
                Url = LegalDocumentUrls.For(document.Id),
            },
        });
    }

    /// <summary>
    /// removes a translation, the guests of that language see the main version again
    /// </summary>
    public async Task<Result> DeleteAsync(int legalDocumentId, CancellationToken ctx = default)
    {
        var document = await dbContext.LegalDocuments
            .AsNoTracking()
            .Where(d => d.Id == legalDocumentId && !d.IsDeleted)
            .Select(d => new { d.Kind, d.Language })
            .SingleOrDefaultAsync(ctx);
        if (document is null)
            return Result.NotFound();

        // ! without a main version a guest whose language has no translation would find nothing
        if (document.Language is null)
            return Result.Invalid(new ValidationError(string.Empty, LegalDocumentRequest.MainVersionCannotBeRemovedMessage));

        // ! a hard delete like a replaced version, the bytes of a removed pdf are not kept
        await dbContext.LegalDocuments
            .Where(d => d.Id == legalDocumentId)
            .ExecuteDeleteAsync(ctx);

        Log.Information("Legal document {LegalDocumentId} removed ({Kind}, {Language})", legalDocumentId, document.Kind, document.Language);
        return Result.Success();
    }
}
