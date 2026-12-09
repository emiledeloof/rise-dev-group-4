using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Legal;
using Rise.Services.Legal;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Legal;
using DomainKind = Rise.Domain.Legal.LegalDocumentKind;
using SharedKind = Rise.Shared.Legal.LegalDocumentKind;

namespace Rise.Services.Tests.Legal;

[Collection(DatabaseCollection.Name)]
public class LegalDocumentServiceShould(PostgresFixture database) : IAsyncLifetime
{
    private static readonly byte[] Pdf = "%PDF-1.7\n%old"u8.ToArray();
    private static readonly byte[] OtherPdf = "%PDF-1.7\n%new"u8.ToArray();

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // saves the entities with its own context so the act step cannot reuse tracked objects
    private async Task ArrangeAsync(params LegalDocument[] documents)
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.LegalDocuments.AddRange(documents);
        await dbContext.SaveChangesAsync();
    }

    private static LegalDocumentRequest.Upload Upload(string? language = null, byte[]? content = null) => new()
    {
        Kind = SharedKind.PrivacyStatement,
        Language = language,
        FileName = "privacy.pdf",
        Content = content ?? OtherPdf,
    };

    private async Task<List<LegalDocument>> LiveDocumentsAsync()
    {
        await using var dbContext = database.CreateDbContext();
        return await dbContext.LegalDocuments.Where(d => !d.IsDeleted).OrderBy(d => d.Id).ToListAsync();
    }

    [Fact]
    public async Task ListTheLiveVersionsMainFirstThenInTheOrderOfTheLanguages()
    {
        await ArrangeAsync(
            new LegalDocument(DomainKind.GeneralTerms, "fr", "terms-fr.pdf", Pdf),
            new LegalDocument(DomainKind.PrivacyStatement, "pl", "privacy-pl.pdf", Pdf),
            new LegalDocument(DomainKind.PrivacyStatement, "nl", "privacy-nl.pdf", Pdf),
            new LegalDocument(DomainKind.PrivacyStatement, null, "privacy.pdf", Pdf),
            new LegalDocument(DomainKind.GeneralTerms, "de", "old.pdf", Pdf) { IsDeleted = true });

        await using var dbContext = database.CreateDbContext();
        var result = await new LegalDocumentService(dbContext).GetIndexAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Versions.Select(v => v.FileName).ShouldBe(["privacy.pdf", "privacy-nl.pdf", "privacy-pl.pdf", "terms-fr.pdf"]);
        var main = result.Value.Versions[0];
        main.Kind.ShouldBe(SharedKind.PrivacyStatement);
        main.Language.ShouldBeNull();
        main.SizeInBytes.ShouldBe(Pdf.Length);
        main.Url.ShouldBe(LegalDocumentUrls.For(main.Id));
    }

    [Fact]
    public async Task StoreAMainVersion()
    {
        await using (var dbContext = database.CreateDbContext())
        {
            var result = await new LegalDocumentService(dbContext).UploadAsync(Upload());

            result.IsSuccess.ShouldBeTrue();
            result.Value.Version.Language.ShouldBeNull();
            result.Value.Version.Url.ShouldBe(LegalDocumentUrls.For(result.Value.Version.Id));
        }

        var stored = (await LiveDocumentsAsync()).ShouldHaveSingleItem();
        stored.Kind.ShouldBe(DomainKind.PrivacyStatement);
        stored.Language.ShouldBeNull();
        stored.Content.ShouldBe(OtherPdf);
    }

    [Fact]
    public async Task ReplaceTheVersionOfTheSameTextAndLanguage()
    {
        var old = new LegalDocument(DomainKind.PrivacyStatement, null, "old.pdf", Pdf);
        var translation = new LegalDocument(DomainKind.PrivacyStatement, "fr", "fr.pdf", Pdf);
        var terms = new LegalDocument(DomainKind.GeneralTerms, null, "terms.pdf", Pdf);
        await ArrangeAsync(old, translation, terms);

        await using (var dbContext = database.CreateDbContext())
            (await new LegalDocumentService(dbContext).UploadAsync(Upload())).IsSuccess.ShouldBeTrue();

        var live = await LiveDocumentsAsync();
        live.Select(d => d.FileName).ShouldBe(["fr.pdf", "terms.pdf", "privacy.pdf"]);
        // * a new row, the url of the old pdf stops working, and its bytes are not kept
        live.ShouldNotContain(d => d.Id == old.Id);
        await using var check = database.CreateDbContext();
        (await check.LegalDocuments.AnyAsync(d => d.Id == old.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task ReplaceOnlyTheTranslationOfThatLanguage()
    {
        await ArrangeAsync(
            new LegalDocument(DomainKind.PrivacyStatement, null, "main.pdf", Pdf),
            new LegalDocument(DomainKind.PrivacyStatement, "fr", "old-fr.pdf", Pdf));

        await using (var dbContext = database.CreateDbContext())
            (await new LegalDocumentService(dbContext).UploadAsync(Upload("fr"))).IsSuccess.ShouldBeTrue();

        (await LiveDocumentsAsync()).Select(d => (d.Language, d.FileName)).ShouldBe([(null, "main.pdf"), ("fr", "privacy.pdf")]);
    }

    [Fact]
    public async Task AcceptATranslationBeforeTheMainVersion()
    {
        await using var dbContext = database.CreateDbContext();

        var result = await new LegalDocumentService(dbContext).UploadAsync(Upload("nl"));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Version.Language.ShouldBe("nl");
    }

    [Fact]
    public async Task RefuseAFileThatIsNotAPdf()
    {
        await using var dbContext = database.CreateDbContext();

        var result = await new LegalDocumentService(dbContext).UploadAsync(Upload(content: [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A]));

        result.Status.ShouldBe(ResultStatus.Invalid);
        var error = result.ValidationErrors.ShouldHaveSingleItem();
        error.Identifier.ShouldBe("Content");
        error.ErrorMessage.ShouldBe(LegalDocumentRequest.NotAPdfMessage);
        (await LiveDocumentsAsync()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("   ", null)]
    [InlineData("privacy.pdf", "es")]
    public async Task AnswerInvalidAndNotAnErrorForWhatTheValidatorWouldHaveStopped(string fileName, string? language)
    {
        await using var dbContext = database.CreateDbContext();
        var request = Upload(language);
        request.FileName = fileName;

        var result = await new LegalDocumentService(dbContext).UploadAsync(request);

        result.Status.ShouldBe(ResultStatus.Invalid);
        (await LiveDocumentsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task RefuseATooBigFile()
    {
        await using var dbContext = database.CreateDbContext();
        var content = new byte[LegalDocumentRequest.MaxSizeInBytes + 1];
        Pdf.CopyTo(content, 0);

        var result = await new LegalDocumentService(dbContext).UploadAsync(Upload(content: content));

        result.ValidationErrors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(LegalDocumentRequest.TooBigMessage);
    }

    [Fact]
    public async Task KeepThePreviousVersionWhenTheNewFileIsRefused()
    {
        await ArrangeAsync(new LegalDocument(DomainKind.PrivacyStatement, null, "main.pdf", Pdf));
        await using (var dbContext = database.CreateDbContext())
            (await new LegalDocumentService(dbContext).UploadAsync(Upload(content: "not a pdf"u8.ToArray()))).IsSuccess.ShouldBeFalse();

        (await LiveDocumentsAsync()).ShouldHaveSingleItem().FileName.ShouldBe("main.pdf");
    }

    [Fact]
    public async Task RemoveATranslation()
    {
        var translation = new LegalDocument(DomainKind.PrivacyStatement, "fr", "fr.pdf", Pdf);
        await ArrangeAsync(new LegalDocument(DomainKind.PrivacyStatement, null, "main.pdf", Pdf), translation);

        await using (var dbContext = database.CreateDbContext())
            (await new LegalDocumentService(dbContext).DeleteAsync(translation.Id)).IsSuccess.ShouldBeTrue();

        (await LiveDocumentsAsync()).ShouldHaveSingleItem().FileName.ShouldBe("main.pdf");
        // ! a hard delete, the bytes of the removed pdf are not kept
        await using var check = database.CreateDbContext();
        (await check.LegalDocuments.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task RefuseToRemoveTheMainVersion()
    {
        var main = new LegalDocument(DomainKind.PrivacyStatement, null, "main.pdf", Pdf);
        await ArrangeAsync(main);

        await using (var dbContext = database.CreateDbContext())
        {
            var result = await new LegalDocumentService(dbContext).DeleteAsync(main.Id);

            result.Status.ShouldBe(ResultStatus.Invalid);
            result.ValidationErrors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(LegalDocumentRequest.MainVersionCannotBeRemovedMessage);
        }

        (await LiveDocumentsAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task AnswerNotFoundWhenAnUnknownPdfIsRemoved()
    {
        await using var dbContext = database.CreateDbContext();

        (await new LegalDocumentService(dbContext).DeleteAsync(999)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task AnswerNotFoundWhenAReplacedPdfIsRemoved()
    {
        var replaced = new LegalDocument(DomainKind.PrivacyStatement, "fr", "fr.pdf", Pdf) { IsDeleted = true };
        await ArrangeAsync(replaced);

        await using var dbContext = database.CreateDbContext();

        (await new LegalDocumentService(dbContext).DeleteAsync(replaced.Id)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ServeTheBytesOfALivePdf()
    {
        var main = new LegalDocument(DomainKind.GeneralTerms, null, "terms.pdf", Pdf);
        await ArrangeAsync(main);

        await using var dbContext = database.CreateDbContext();
        var result = await new LegalDocumentReader(dbContext).GetAsync(main.Id);

        result.IsSuccess.ShouldBeTrue();
        result.Value.FileName.ShouldBe("terms.pdf");
        result.Value.Content.ShouldBe(Pdf);
    }

    [Fact]
    public async Task NotServeAReplacedPdf()
    {
        var replaced = new LegalDocument(DomainKind.GeneralTerms, null, "terms.pdf", Pdf) { IsDeleted = true };
        await ArrangeAsync(replaced);

        await using var dbContext = database.CreateDbContext();

        (await new LegalDocumentReader(dbContext).GetAsync(replaced.Id)).Status.ShouldBe(ResultStatus.NotFound);
    }
}
