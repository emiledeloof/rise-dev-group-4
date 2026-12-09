using Rise.Shared.Legal;
using Shouldly;

namespace Rise.Client.Legal;

public class LegalDocumentPickShould
{
    private static LegalDocumentDto.Version Version(int id, LegalDocumentKind kind, string? language) => new()
    {
        Id = id,
        Kind = kind,
        Language = language,
        FileName = $"{id}.pdf",
        SizeInBytes = 10,
        UploadedAt = DateTime.UtcNow,
        Url = LegalDocumentUrls.For(id),
    };

    private static readonly List<LegalDocumentDto.Version> Versions =
    [
        Version(1, LegalDocumentKind.PrivacyStatement, null),
        Version(2, LegalDocumentKind.PrivacyStatement, "fr"),
        Version(3, LegalDocumentKind.GeneralTerms, "nl"),
    ];

    [Fact]
    public void GiveTheTranslationOfTheLanguage()
        => LegalDocumentDto.Pick(Versions, LegalDocumentKind.PrivacyStatement, "fr")!.Id.ShouldBe(2);

    [Fact]
    public void FallBackOnTheMainVersion()
        => LegalDocumentDto.Pick(Versions, LegalDocumentKind.PrivacyStatement, "de")!.Id.ShouldBe(1);

    [Fact]
    public void GiveNothingWithoutTranslationOrMainVersion()
        => LegalDocumentDto.Pick(Versions, LegalDocumentKind.GeneralTerms, "de").ShouldBeNull();

    [Fact]
    public void NeverGiveThePdfOfTheOtherText()
        => LegalDocumentDto.Pick(Versions, LegalDocumentKind.GeneralTerms, "fr").ShouldBeNull();

    [Fact]
    public void BuildTheUrlOfAPdf() => LegalDocumentUrls.For(4).ShouldBe("api/legal-documents/4/pdf");
}
