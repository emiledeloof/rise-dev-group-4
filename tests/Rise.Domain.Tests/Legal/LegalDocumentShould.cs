using Rise.Domain.Legal;

namespace Rise.Domain.Tests.Legal;

public class LegalDocumentShould
{
    private static readonly byte[] Pdf = "%PDF-1.7\n%test"u8.ToArray();

    [Fact]
    public void KeepAMainVersionForEveryLanguage()
    {
        var document = new LegalDocument(LegalDocumentKind.PrivacyStatement, null, "privacy.pdf", Pdf);

        document.Kind.ShouldBe(LegalDocumentKind.PrivacyStatement);
        document.Language.ShouldBeNull();
        document.IsMainVersion.ShouldBeTrue();
        document.FileName.ShouldBe("privacy.pdf");
        document.Content.ShouldBe(Pdf);
        document.SizeInBytes.ShouldBe(Pdf.Length);
    }

    [Theory]
    [InlineData("fr", "fr")]
    [InlineData(" NL ", "nl")]
    public void KeepTheLanguageOfATranslation(string language, string expected)
    {
        var document = new LegalDocument(LegalDocumentKind.GeneralTerms, language, "terms.pdf", Pdf);

        document.Language.ShouldBe(expected);
        document.IsMainVersion.ShouldBeFalse();
    }

    [Theory]
    [InlineData("es")]
    [InlineData(" ")]
    public void RefuseALanguageTheSiteDoesNotHave(string language)
        => Should.Throw<ArgumentException>(() => new LegalDocument(LegalDocumentKind.GeneralTerms, language, "terms.pdf", Pdf));

    [Fact]
    public void RefuseAnUnknownKind()
        => Should.Throw<ArgumentException>(() => new LegalDocument((LegalDocumentKind)99, null, "terms.pdf", Pdf));

    [Fact]
    public void KeepOnlyTheNameOfTheFile()
        => new LegalDocument(LegalDocumentKind.GeneralTerms, null, @"C:\fakepath\terms.pdf", Pdf).FileName.ShouldBe("terms.pdf");

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void RequireAFileName(string fileName)
        => Should.Throw<ArgumentException>(() => new LegalDocument(LegalDocumentKind.GeneralTerms, null, fileName, Pdf));

    [Fact]
    public void RefuseATooLongFileName()
        => Should.Throw<ArgumentException>(() =>
            new LegalDocument(LegalDocumentKind.GeneralTerms, null, new string('a', LegalDocument.FileNameMaxLength) + ".pdf", Pdf));

    [Fact]
    public void RefuseAnEmptyFile()
        => Should.Throw<ArgumentException>(() => new LegalDocument(LegalDocumentKind.GeneralTerms, null, "terms.pdf", []));

    [Fact]
    public void RefuseAFileThatIsNotAPdf()
        => Should.Throw<ArgumentException>(() =>
            new LegalDocument(LegalDocumentKind.GeneralTerms, null, "terms.pdf", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A]));

    [Fact]
    public void RefuseATooBigFile()
    {
        var content = new byte[LegalDocument.MaxSizeInBytes + 1];
        Pdf.CopyTo(content, 0);

        Should.Throw<ArgumentException>(() => new LegalDocument(LegalDocumentKind.GeneralTerms, null, "terms.pdf", content));
    }
}
