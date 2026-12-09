using Ardalis.Result;
using Rise.Client.Common;
using Rise.Client.Pages;
using Rise.Shared.Legal;
using Shouldly;
using static Rise.Client.Legal.FakeLegalDocumentService;

namespace Rise.Client.Legal;

public class LegalDocumentPageShould : BunitContext
{
    private readonly FakeLegalDocumentService _documents = new();

    public LegalDocumentPageShould()
    {
        Services.AddSingleton<ILegalDocumentService>(_documents);
    }

    private TestAppTextProvider Texts => (TestAppTextProvider)Services.GetRequiredService<IAppTextProvider>();

    [Fact]
    public void ShowThePdfOfThePrivacyStatement()
    {
        _documents.Versions.Add(Version(1, LegalDocumentKind.PrivacyStatement, fileName: "privacy.pdf"));
        _documents.Versions.Add(Version(2, LegalDocumentKind.GeneralTerms, fileName: "terms.pdf"));

        var cut = Render<Privacy>();

        cut.Find("h1").TextContent.ShouldBe("Privacy statement");
        cut.Find("iframe").GetAttribute("src").ShouldBe("api/legal-documents/1/pdf");
        cut.Find("iframe").GetAttribute("title").ShouldBe("Preview of the document: Privacy statement");
        var open = cut.Find("a.legal-open");
        open.GetAttribute("href").ShouldBe("api/legal-documents/1/pdf");
        open.GetAttribute("target").ShouldBe("_blank");
        open.GetAttribute("aria-label").ShouldBe("Open the PDF (opens in a new tab)");
        cut.Find("a.legal-download").GetAttribute("download").ShouldBe("privacy.pdf");
    }

    [Fact]
    public void ShowThePdfOfTheGeneralTerms()
    {
        _documents.Versions.Add(Version(1, LegalDocumentKind.PrivacyStatement));
        _documents.Versions.Add(Version(2, LegalDocumentKind.GeneralTerms));

        var cut = Render<Terms>();

        cut.Find("h1").TextContent.ShouldBe("General terms and conditions");
        cut.Find("iframe").GetAttribute("src").ShouldBe("api/legal-documents/2/pdf");
    }

    [Fact]
    public void TellWhenTheDocumentWasLastUpdated()
    {
        _documents.Versions.Add(Version(1, LegalDocumentKind.PrivacyStatement));

        var cut = Render<Privacy>();

        cut.Find(".legal-updated").TextContent.ShouldStartWith("Last updated on ");
        cut.Find(".legal-updated").TextContent.ShouldContain("2026");
    }

    [Fact]
    public void ShowTheTranslationOfTheLanguageOfTheGuest()
    {
        Texts.Language = "fr";
        _documents.Versions.Add(Version(1, LegalDocumentKind.PrivacyStatement));
        _documents.Versions.Add(Version(2, LegalDocumentKind.PrivacyStatement, "fr"));

        var cut = Render<Privacy>();

        cut.Find("iframe").GetAttribute("src").ShouldBe("api/legal-documents/2/pdf");
        cut.FindAll(".legal-note").ShouldBeEmpty();
    }

    [Fact]
    public void ShowTheMainVersionWithANoteWhenTheLanguageHasNoTranslation()
    {
        Texts.Language = "de";
        _documents.Versions.Add(Version(1, LegalDocumentKind.PrivacyStatement));
        _documents.Versions.Add(Version(2, LegalDocumentKind.PrivacyStatement, "fr"));

        var cut = Render<Privacy>();

        cut.Find("iframe").GetAttribute("src").ShouldBe("api/legal-documents/1/pdf");
        cut.Find(".legal-note").TextContent.Trim().ShouldBe("This document is shown in its original version.");
    }

    [Fact]
    public void LeaveOutTheNoteWhenTheDocumentHasNoTranslationAtAll()
    {
        Texts.Language = "de";
        _documents.Versions.Add(Version(1, LegalDocumentKind.PrivacyStatement));

        var cut = Render<Privacy>();

        cut.FindAll(".legal-note").ShouldBeEmpty();
    }

    [Fact]
    public void ShowTheOtherPdfWhenTheGuestPicksAnOtherLanguage()
    {
        _documents.Versions.Add(Version(1, LegalDocumentKind.PrivacyStatement));
        _documents.Versions.Add(Version(2, LegalDocumentKind.PrivacyStatement, "nl"));
        var cut = Render<Privacy>();
        cut.Find("iframe").GetAttribute("src").ShouldBe("api/legal-documents/1/pdf");

        Texts.Language = "nl";
        Texts.RaiseLanguageChanged();

        cut.WaitForAssertion(() => cut.Find("iframe").GetAttribute("src").ShouldBe("api/legal-documents/2/pdf"));
    }

    [Fact]
    public void SayTheDocumentComesSoonWhenThereIsNoPdf()
    {
        _documents.Versions.Add(Version(1, LegalDocumentKind.GeneralTerms));

        var cut = Render<Privacy>();

        cut.Find(".legal-empty").TextContent.ShouldBe("This document will be available here soon.");
        cut.FindAll("iframe").ShouldBeEmpty();
        cut.FindAll(".legal-updated").ShouldBeEmpty();
    }

    [Fact]
    public void ExplainWhenTheDocumentsCannotBeLoaded()
    {
        _documents.IndexAnswer = Result.Error("down");

        var cut = Render<Privacy>();

        cut.Find(".inline-alert.is-error .inline-alert-message").TextContent.ShouldBe("The document could not be loaded, please try again later.");
        cut.FindAll("iframe").ShouldBeEmpty();
        cut.FindAll(".legal-empty").ShouldBeEmpty();
    }
}
