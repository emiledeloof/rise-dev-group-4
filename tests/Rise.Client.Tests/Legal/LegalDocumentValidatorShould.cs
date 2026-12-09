using Rise.Shared.Legal;
using Shouldly;

namespace Rise.Client.Legal;

public class LegalDocumentValidatorShould
{
    private static readonly byte[] Pdf = "%PDF-1.7\n%test"u8.ToArray();

    private static LegalDocumentRequest.Upload Valid() => new()
    {
        Kind = LegalDocumentKind.PrivacyStatement,
        Language = null,
        FileName = "privacy.pdf",
        Content = Pdf,
    };

    private static IEnumerable<string> ErrorsOf(LegalDocumentRequest.Upload request)
        => new LegalDocumentRequest.Upload.Validator().Validate(request).Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}");

    [Fact]
    public void AcceptAMainVersion() => ErrorsOf(Valid()).ShouldBeEmpty();

    [Fact]
    public void AcceptATranslation()
    {
        var request = Valid();
        request.Language = "fr";

        ErrorsOf(request).ShouldBeEmpty();
    }

    [Fact]
    public void RefuseAnUnknownKind()
    {
        var request = Valid();
        request.Kind = (LegalDocumentKind)99;

        ErrorsOf(request).ShouldBe(["Kind: Choose the privacy statement or the general terms."]);
    }

    [Theory]
    [InlineData("es")]
    [InlineData("FR")]
    [InlineData("")]
    public void RefuseALanguageTheSiteDoesNotOffer(string language)
    {
        var request = Valid();
        request.Language = language;

        ErrorsOf(request).ShouldBe(["Language: This language is not offered on the site."]);
    }

    [Fact]
    public void RequireAFile()
    {
        var request = Valid();
        request.Content = [];

        ErrorsOf(request).ShouldBe(["Content: Choose a PDF to upload."]);
    }

    [Fact]
    public void RefuseAFileThatIsNotAPdfWhateverItsName()
    {
        var request = Valid();
        request.Content = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

        ErrorsOf(request).ShouldBe([$"Content: {LegalDocumentRequest.NotAPdfMessage}"]);
    }

    [Fact]
    public void RefuseATooBigFile()
    {
        var request = Valid();
        request.Content = new byte[LegalDocumentRequest.MaxSizeInBytes + 1];
        Pdf.CopyTo(request.Content, 0);

        ErrorsOf(request).ShouldBe([$"Content: {LegalDocumentRequest.TooBigMessage}"]);
    }

    [Fact]
    public void RefuseATooLongFileName()
    {
        var request = Valid();
        request.FileName = new string('a', LegalDocumentRequest.FileNameMaxLength) + ".pdf";

        ErrorsOf(request).ShouldBe(["FileName: The file name cannot exceed 255 characters."]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(@"C:\fakepath\")]
    public void RequireAFileName(string fileName)
    {
        var request = Valid();
        request.FileName = fileName;

        ErrorsOf(request).ShouldBe(["FileName: The file has no name."]);
    }
}
