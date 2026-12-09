using Ardalis.Result;
using Rise.Shared.Legal;

namespace Rise.Client.Legal;

/// <summary>
/// legal pdfs kept in memory, registered for every bunit test by the base context because the legal pages read them
/// </summary>
public class FakeLegalDocumentService : ILegalDocumentService
{
    /// <summary>pdfs answered by the list, in order</summary>
    public List<LegalDocumentDto.Version> Versions { get; } = [];

    /// <summary>answer of the list instead of <see cref="Versions"/>, eg an error</summary>
    public Result<LegalDocumentResponse.Index>? IndexAnswer { get; set; }

    /// <summary>answer of upload instead of saving, eg the refusal of the server</summary>
    public Result<LegalDocumentResponse.Upload>? UploadAnswer { get; set; }

    /// <summary>answer of delete instead of deleting</summary>
    public Result? DeleteAnswer { get; set; }

    public List<LegalDocumentRequest.Upload> Uploaded { get; } = [];
    public List<int> Deleted { get; } = [];

    public static LegalDocumentDto.Version Version(int id, LegalDocumentKind kind, string? language = null, string? fileName = null) => new()
    {
        Id = id,
        Kind = kind,
        Language = language,
        FileName = fileName ?? $"document-{id}.pdf",
        SizeInBytes = 250 * 1024,
        UploadedAt = new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc),
        Url = LegalDocumentUrls.For(id),
    };

    public Task<Result<LegalDocumentResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
        => Task.FromResult(IndexAnswer ?? Result.Success(new LegalDocumentResponse.Index { Versions = Versions.ToList() }));

    public Task<Result<LegalDocumentResponse.Upload>> UploadAsync(LegalDocumentRequest.Upload request, CancellationToken ctx = default)
    {
        Uploaded.Add(request);
        if (UploadAnswer is not null)
            return Task.FromResult(UploadAnswer);

        // like the server, the new pdf replaces the version of the same text and language
        Versions.RemoveAll(v => v.Kind == request.Kind && v.Language == request.Language);
        var id = Versions.Count == 0 ? 1 : Versions.Max(v => v.Id) + 1;
        var version = Version(id, request.Kind, request.Language, request.FileName);
        version.SizeInBytes = request.Content.Length;
        Versions.Add(version);
        return Task.FromResult(Result.Success(new LegalDocumentResponse.Upload { Version = version }));
    }

    public Task<Result> DeleteAsync(int legalDocumentId, CancellationToken ctx = default)
    {
        Deleted.Add(legalDocumentId);
        if (DeleteAnswer is not null)
            return Task.FromResult(DeleteAnswer);

        Versions.RemoveAll(v => v.Id == legalDocumentId);
        return Task.FromResult(Result.Success());
    }
}
