using Ardalis.Result;
using Microsoft.AspNetCore.Components.Forms;
using Rise.Client.Common;
using Rise.Shared.Legal;
using Shouldly;
using static Rise.Client.Legal.FakeLegalDocumentService;

namespace Rise.Client.Legal;

/// <summary>
/// the legal part of the content manager
/// </summary>
public class LegalDocumentsManagerShould : BunitContext
{
    private static readonly byte[] Pdf = "%PDF-1.7\n%test"u8.ToArray();
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];

    private readonly FakeLegalDocumentService _documents = new();
    private readonly ToastService _toasts = new();

    public LegalDocumentsManagerShould()
    {
        Services.AddSingleton<ILegalDocumentService>(_documents);
        Services.AddSingleton(_toasts);
    }

    private static void Upload(IRenderedComponent<LegalDocumentsManager> cut, string slot, byte[] content, string fileName = "document.pdf")
        => cut.FindComponents<InputFile>()
            .Single(i => i.Instance.AdditionalAttributes!["id"].ToString() == $"legal-file-{slot}")
            .UploadFiles(InputFileContent.CreateFromBinary(content, fileName));

    [Fact]
    public void ShowACardPerLegalTextWithAMainVersionAndEveryLanguage()
    {
        var cut = Render<LegalDocumentsManager>();

        cut.FindAll(".legal-doc h3").Select(h => h.TextContent).ShouldBe(["General terms and conditions", "Privacy statement"]);
        var terms = cut.FindAll(".legal-doc")[0];
        terms.QuerySelector(".legal-slot.is-main .legal-slot-name")!.TextContent.ShouldContain("Main version");
        terms.QuerySelector(".legal-slot.is-main .legal-required").ShouldNotBeNull();
        terms.QuerySelectorAll(".legal-translations .legal-slot-name").Select(n => n.TextContent)
            .ShouldBe(["English", "Dutch", "French", "German", "Italian", "Polish"]);
    }

    [Fact]
    public void MarkATextWithoutMainVersionAsNotPublished()
    {
        var cut = Render<LegalDocumentsManager>();

        cut.FindAll(".legal-status").Select(s => s.TextContent).ShouldBe(["Not published", "Not published"]);
        cut.FindAll(".legal-file").ShouldBeEmpty();
        cut.FindAll(".legal-slot.is-main .legal-upload").Select(b => b.TextContent.Trim()).ShouldBe(["Upload PDF", "Upload PDF"]);
    }

    [Fact]
    public void ShowTheStoredPdfsAndWhichLanguagesUseTheMainVersion()
    {
        _documents.Versions.Add(Version(1, LegalDocumentKind.PrivacyStatement, fileName: "privacy.pdf"));
        _documents.Versions.Add(Version(2, LegalDocumentKind.PrivacyStatement, "fr", "confidentialite.pdf"));

        var cut = Render<LegalDocumentsManager>();

        var privacy = cut.FindAll(".legal-doc")[1];
        privacy.QuerySelector(".legal-status")!.TextContent.ShouldBe("Published");
        var main = privacy.QuerySelector(".legal-slot.is-main .legal-file")!;
        main.GetAttribute("href").ShouldBe("api/legal-documents/1/pdf");
        main.GetAttribute("target").ShouldBe("_blank");
        main.QuerySelector(".legal-file-name")!.TextContent.ShouldBe("privacy.pdf");
        main.QuerySelector(".legal-file-meta")!.TextContent.ShouldStartWith("250 KB");

        var languages = privacy.QuerySelectorAll(".legal-translations .legal-slot");
        languages[2].QuerySelector(".legal-file-name")!.TextContent.ShouldBe("confidentialite.pdf");
        languages[1].QuerySelector(".legal-slot-hint")!.TextContent.ShouldBe("Uses the main version");
    }

    [Fact]
    public void WarnThatTheMainVersionIsMissingWhenOnlyTranslationsExist()
    {
        _documents.Versions.Add(Version(1, LegalDocumentKind.GeneralTerms, "fr"));

        var cut = Render<LegalDocumentsManager>();

        cut.FindAll(".legal-status").Select(s => s.TextContent).ShouldBe(["Main version missing", "Not published"]);
    }

    [Fact]
    public void AcceptTheSameFileAgainAfterItWasRefused()
    {
        var cut = Render<LegalDocumentsManager>();
        var before = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0].Instance;

        Upload(cut, "generalterms-main", Png);

        // * a new input, the browser fires a change even for the same file
        cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0].Instance.ShouldNotBeSameAs(before);
    }

    [Fact]
    public void RefuseATooBigFileWithoutReadingIt()
    {
        var cut = Render<LegalDocumentsManager>();

        Upload(cut, "generalterms-main", new byte[LegalDocumentRequest.MaxSizeInBytes + 1]);

        _documents.Uploaded.ShouldBeEmpty();
        cut.Find(".inline-alert.is-error .inline-alert-message").TextContent.ShouldBe(LegalDocumentRequest.TooBigMessage);
    }

    [Fact]
    public void SayALanguageHasNoPdfYetWhenTheMainVersionIsMissingToo()
    {
        var cut = Render<LegalDocumentsManager>();

        cut.FindAll(".legal-doc")[0].QuerySelector(".legal-translations .legal-slot-hint")!.TextContent.ShouldBe("No PDF yet");
    }

    [Fact]
    public void UploadTheMainVersion()
    {
        var cut = Render<LegalDocumentsManager>();

        Upload(cut, "privacystatement-main", Pdf, "privacy.pdf");

        var request = _documents.Uploaded.ShouldHaveSingleItem();
        request.Kind.ShouldBe(LegalDocumentKind.PrivacyStatement);
        request.Language.ShouldBeNull();
        request.FileName.ShouldBe("privacy.pdf");
        request.Content.ShouldBe(Pdf);
        cut.WaitForAssertion(() => cut.FindAll(".legal-doc")[1].QuerySelector(".legal-status")!.TextContent.ShouldBe("Published"));
        cut.FindAll(".legal-doc")[1].QuerySelector(".legal-slot.is-main .legal-file-name")!.TextContent.ShouldBe("privacy.pdf");
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Success);
        toast.Message.ShouldBe("Privacy statement (main version) saved.");
    }

    [Fact]
    public void ReplaceATranslation()
    {
        _documents.Versions.Add(Version(1, LegalDocumentKind.GeneralTerms));
        _documents.Versions.Add(Version(2, LegalDocumentKind.GeneralTerms, "nl", "oud.pdf"));
        var cut = Render<LegalDocumentsManager>();

        Upload(cut, "generalterms-nl", Pdf, "voorwaarden.pdf");

        _documents.Uploaded.ShouldHaveSingleItem().Language.ShouldBe("nl");
        cut.WaitForAssertion(() =>
            cut.FindAll(".legal-doc")[0].QuerySelectorAll(".legal-translations .legal-slot")[1]
                .QuerySelector(".legal-file-name")!.TextContent.ShouldBe("voorwaarden.pdf"));
        cut.Markup.ShouldNotContain("oud.pdf");
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("General terms and conditions (Dutch) saved.");
    }

    [Fact]
    public void RefuseAFileThatIsNotAPdfNextToItsSlot()
    {
        var cut = Render<LegalDocumentsManager>();

        Upload(cut, "generalterms-main", Png, "terms.pdf");

        _documents.Uploaded.ShouldBeEmpty();
        var alert = cut.Find(".legal-slot.is-main .inline-alert.is-error .inline-alert-message");
        alert.TextContent.ShouldBe(LegalDocumentRequest.NotAPdfMessage);
        _toasts.Items.ShouldBeEmpty();
    }

    [Fact]
    public void ShowTheRefusalOfTheServerNextToItsSlot()
    {
        _documents.UploadAnswer = Result.Conflict("Another PDF was uploaded for this document at the same time.");
        var cut = Render<LegalDocumentsManager>();

        Upload(cut, "privacystatement-de", Pdf);

        cut.WaitForAssertion(() =>
            cut.Find(".inline-alert.is-error .inline-alert-message").TextContent
                .ShouldBe("Another PDF was uploaded for this document at the same time."));
        cut.FindAll(".legal-file").ShouldBeEmpty();
    }

    [Fact]
    public void ClearTheErrorOfASlotWhenAValidPdfFollows()
    {
        var cut = Render<LegalDocumentsManager>();
        Upload(cut, "generalterms-main", Png);
        cut.FindAll(".inline-alert.is-error").ShouldHaveSingleItem();

        Upload(cut, "generalterms-main", Pdf);

        cut.WaitForAssertion(() => cut.FindAll(".inline-alert.is-error").ShouldBeEmpty());
    }

    [Fact]
    public void RemoveATranslationAfterConfirmation()
    {
        _documents.Versions.Add(Version(1, LegalDocumentKind.PrivacyStatement));
        _documents.Versions.Add(Version(2, LegalDocumentKind.PrivacyStatement, "fr"));
        var cut = Render<LegalDocumentsManager>();

        cut.FindButton("Delete").Click();
        cut.FindButton("Confirm delete").Click();

        _documents.Deleted.ShouldBe([2]);
        cut.WaitForAssertion(() =>
            cut.FindAll(".legal-doc")[1].QuerySelectorAll(".legal-translations .legal-slot")[2]
                .QuerySelector(".legal-slot-hint")!.TextContent.ShouldBe("Uses the main version"));
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("Privacy statement (French) removed, this language shows the main version again.");
    }

    [Fact]
    public void NeverOfferToRemoveTheMainVersion()
    {
        _documents.Versions.Add(Version(1, LegalDocumentKind.PrivacyStatement));

        var cut = Render<LegalDocumentsManager>();

        cut.FindAll(".legal-slot.is-main .admin-actions").ShouldBeEmpty();
        cut.FindAll("button").ShouldNotContain(b => b.TextContent.Trim() == "Delete");
    }

    [Fact]
    public void KeepATranslationTheServerDidNotRemove()
    {
        _documents.Versions.Add(Version(2, LegalDocumentKind.PrivacyStatement, "fr", "fr.pdf"));
        _documents.DeleteAnswer = Result.NotFound();
        var cut = Render<LegalDocumentsManager>();

        cut.FindButton("Delete").Click();
        cut.FindButton("Confirm delete").Click();

        cut.WaitForAssertion(() => _toasts.Items.ShouldHaveSingleItem().Kind.ShouldBe(FeedbackKind.Error));
        cut.Find(".legal-file-name").TextContent.ShouldBe("fr.pdf");
    }

    [Fact]
    public void ExplainWhenTheDocumentsCannotBeLoaded()
    {
        _documents.IndexAnswer = Result.Error("down");

        var cut = Render<LegalDocumentsManager>();

        cut.Find(".inline-alert.is-error .inline-alert-message").TextContent
            .ShouldBe("The legal documents could not be loaded, please try again later.");
        cut.FindAll(".legal-doc").ShouldBeEmpty();
    }
}
