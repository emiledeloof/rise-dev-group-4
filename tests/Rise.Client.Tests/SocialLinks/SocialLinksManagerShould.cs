using Ardalis.Result;
using Rise.Client.Common;
using Rise.Client.Media;
using Rise.Shared.Media;
using Rise.Shared.SocialLinks;
using Shouldly;

namespace Rise.Client.SocialLinks;

/// <summary>
/// the social media part of the content manager
/// </summary>
public class SocialLinksManagerShould : BunitContext
{
    private readonly FakeSocialLinkService _socialLinks = new();
    private readonly FakeMediaService _mediaService = new();
    private readonly ToastService _toasts = new();

    public SocialLinksManagerShould()
    {
        Services.AddSingleton<ISocialLinkService>(_socialLinks);
        Services.AddSingleton<IMediaService>(_mediaService);
        Services.AddSingleton(_toasts);
        // the unsaved changes guard and the dialog call js
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private void ArrangeInstagram()
        => _socialLinks.Links.Add(FakeSocialLinkService.Link(1, "Instagram", "https://www.instagram.com/stazzu", "api/media/1"));

    // opens the new link form and fills it, the logo is the first image of the library
    private static void FillNewLink(IRenderedComponent<SocialLinksManager> cut, string name = "LinkedIn", string url = "https://www.linkedin.com/company/stazzu")
    {
        cut.Find(".social-new").Click();
        cut.Find("#social-name").Change(name);
        cut.Find("#social-url").Change(url);
        cut.Find("#social-logo .media-picker-choose").Click();
        cut.FindAll(".media-picker-panel .media-thumb")[0].Click();
        cut.Find(".media-picker-confirm").Click();
    }

    private static IEnumerable<string> FieldErrors(IRenderedComponent<SocialLinksManager> cut)
        => cut.FindAll(".social-form .help.is-danger").Select(e => e.TextContent.Trim());

    [Fact]
    public void ShowTheLinksWithTheirLogo()
    {
        ArrangeInstagram();

        var cut = Render<SocialLinksManager>();

        var row = cut.Find(".social-table tbody tr");
        row.QuerySelector(".social-name")!.TextContent.Trim().ShouldBe("Instagram");
        row.QuerySelector(".social-logo img")!.GetAttribute("src").ShouldBe("api/media/1");
        row.QuerySelector(".social-url a")!.GetAttribute("href").ShouldBe("https://www.instagram.com/stazzu");
    }

    [Fact]
    public void ShowAnEmptyStateWithoutLinks()
    {
        var cut = Render<SocialLinksManager>();

        cut.Find(".social-empty").TextContent.ShouldContain("No social media links yet");
        cut.FindAll(".social-table").ShouldBeEmpty();
    }

    [Fact]
    public void ShowAnInlineAlertWhenTheLinksCannotBeLoaded()
    {
        _socialLinks.IndexAnswer = Result.Error("down");

        var cut = Render<SocialLinksManager>();

        cut.Find(".inline-alert.is-error .inline-alert-message").TextContent
            .ShouldBe("The social media links could not be loaded, please try again later.");
        cut.FindAll(".social-empty").ShouldBeEmpty();
        cut.Find(".social-new").HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public void CreateALink()
    {
        var cut = Render<SocialLinksManager>();

        FillNewLink(cut);
        cut.Find(".social-form").Submit();

        var created = _socialLinks.Created.ShouldHaveSingleItem();
        created.Name.ShouldBe("LinkedIn");
        created.Url.ShouldBe("https://www.linkedin.com/company/stazzu");
        created.LogoUrl.ShouldBe(MediaUrls.For(2));
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Success);
        toast.Message.ShouldBe("Social media link 'LinkedIn' saved.");
        cut.FindAll(".social-panel").ShouldBeEmpty();
        cut.Find(".social-table .social-name").TextContent.Trim().ShouldBe("LinkedIn");
    }

    [Fact]
    public void ExplainEveryMissingFieldAndSendNothing()
    {
        var cut = Render<SocialLinksManager>();
        cut.Find(".social-new").Click();

        cut.Find(".social-form").Submit();

        _socialLinks.Created.ShouldBeEmpty();
        FieldErrors(cut).ShouldBe([
            // in the order of the form: the logo on the left, then the name and the link
            "A logo is required, upload one or choose it from the library.",
            "A name is required, for example Instagram.",
            "A link is required.",
        ]);
    }

    [Fact]
    public void RefuseALinkThatIsNotAWebAddress()
    {
        var cut = Render<SocialLinksManager>();
        FillNewLink(cut, url: "www.linkedin.com/company/stazzu");

        cut.Find(".social-form").Submit();

        _socialLinks.Created.ShouldBeEmpty();
        FieldErrors(cut).ShouldHaveSingleItem().ShouldStartWith("The link must be a full web address");
    }

    [Fact]
    public void ShowTheRefusalOfTheServerUnderItsField()
    {
        ArrangeInstagram();
        _socialLinks.SaveAnswer = Result.Invalid(new ValidationError("Name", "A link named 'instagram' already exists."));
        var cut = Render<SocialLinksManager>();
        FillNewLink(cut, name: "instagram");

        cut.Find(".social-form").Submit();

        FieldErrors(cut).ShouldBe(["A link named 'instagram' already exists."]);
        cut.Find(".social-form .inline-alert-message").TextContent.ShouldBe("Please correct the highlighted fields.");
        cut.Find(".social-panel").ShouldNotBeNull();
        _toasts.Items.ShouldBeEmpty();
    }

    [Fact]
    public void ShowARuleOfTheWholeFormInTheAlertOfTheForm()
    {
        _socialLinks.SaveAnswer = Result.Invalid(new ValidationError(string.Empty, SocialLinkRequest.TooManyLinksMessage));
        var cut = Render<SocialLinksManager>();
        FillNewLink(cut);

        cut.Find(".social-form").Submit();

        cut.Find(".social-form .inline-alert-message").TextContent.ShouldBe(SocialLinkRequest.TooManyLinksMessage);
        FieldErrors(cut).ShouldBeEmpty();
    }

    [Fact]
    public void SendAgainOnceTheRefusedFieldIsFixed()
    {
        _socialLinks.SaveAnswer = Result.Invalid(new ValidationError("Name", "A link named 'Instagram' already exists."));
        var cut = Render<SocialLinksManager>();
        FillNewLink(cut, name: "Instagram");
        cut.Find(".social-form").Submit();

        _socialLinks.SaveAnswer = null;
        cut.Find("#social-name").Change("Instagram Stories");
        FieldErrors(cut).ShouldBeEmpty();
        cut.Find(".social-form").Submit();

        _socialLinks.Created.Select(c => c.Name).ShouldBe(["Instagram", "Instagram Stories"]);
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("Social media link 'Instagram Stories' saved.");
    }

    [Fact]
    public void ShowTheMessageOfTheServerForAnOtherFailure()
    {
        _socialLinks.SaveAnswer = Result.Error("The database is not reachable.");
        var cut = Render<SocialLinksManager>();
        FillNewLink(cut);

        cut.Find(".social-form").Submit();

        cut.Find(".social-form .inline-alert-message").TextContent.ShouldBe("The database is not reachable.");
        cut.Find(".social-panel").ShouldNotBeNull();
    }

    [Fact]
    public void FillTheEditFormWithTheSavedLink()
    {
        ArrangeInstagram();
        var cut = Render<SocialLinksManager>();

        cut.FindButton("Edit").Click();

        cut.Find("#social-form-heading").TextContent.ShouldBe("Edit social media link");
        cut.Find("#social-name").GetAttribute("value").ShouldBe("Instagram");
        cut.Find("#social-url").GetAttribute("value").ShouldBe("https://www.instagram.com/stazzu");
        cut.Find("#social-logo .media-picker-preview img").GetAttribute("src").ShouldBe("api/media/1");
    }

    [Fact]
    public void SaveTheChangedLink()
    {
        ArrangeInstagram();
        var cut = Render<SocialLinksManager>();
        cut.FindButton("Edit").Click();

        cut.Find("#social-url").Change("https://www.instagram.com/stazzu.sardinia");
        cut.Find(".social-form").Submit();

        var edited = _socialLinks.Edited.ShouldHaveSingleItem();
        edited.SocialLinkId.ShouldBe(1);
        edited.Url.ShouldBe("https://www.instagram.com/stazzu.sardinia");
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("Social media link 'Instagram' saved.");
        cut.Find(".social-url a").GetAttribute("href").ShouldBe("https://www.instagram.com/stazzu.sardinia");
    }

    [Fact]
    public void TellWhenTheEditedLinkWasDeletedMeanwhile()
    {
        ArrangeInstagram();
        _socialLinks.SaveAnswer = Result.NotFound();
        var cut = Render<SocialLinksManager>();
        cut.FindButton("Edit").Click();

        cut.Find("#social-url").Change("https://www.instagram.com/other");
        cut.Find(".social-form").Submit();

        cut.Find(".social-form .inline-alert-message").TextContent.ShouldStartWith("This link no longer exists");
    }

    [Fact]
    public void DeleteALinkAfterTheConfirmation()
    {
        ArrangeInstagram();
        var cut = Render<SocialLinksManager>();

        cut.FindButton("Delete").Click();
        cut.FindButton("Confirm delete").Click();

        _socialLinks.Deleted.ShouldBe([1]);
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("Social media link 'Instagram' deleted.");
        cut.Find(".social-empty").ShouldNotBeNull();
    }

    [Fact]
    public void ShowWhyALinkCouldNotBeDeleted()
    {
        ArrangeInstagram();
        _socialLinks.DeleteAnswer = Result.Error("The database is not reachable.");
        var cut = Render<SocialLinksManager>();

        cut.FindButton("Delete").Click();
        cut.FindButton("Confirm delete").Click();

        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Error);
        toast.Message.ShouldBe("The database is not reachable.");
        cut.FindAll(".social-table tbody tr").Count.ShouldBe(1);
    }

    [Fact]
    public void AskBeforeClosingAFormWithChanges()
    {
        var cut = Render<SocialLinksManager>();
        cut.Find(".social-new").Click();
        cut.Find("#social-name").Change("TikTok");

        cut.Find(".social-cancel").Click();

        cut.Find(".unsaved-dialog").ShouldNotBeNull();
    }

    [Fact]
    public void LetNoNewLinkInAFullFooter()
    {
        for (var i = 1; i <= SocialLinkRequest.MaxLinks; i++)
            _socialLinks.Links.Add(FakeSocialLinkService.Link(i, $"Channel {i}"));

        var cut = Render<SocialLinksManager>();

        cut.Find(".social-new").HasAttribute("disabled").ShouldBeTrue();
        cut.Find(".social-hint").TextContent.ShouldBe("The footer shows at most 10 links. Delete one to add another.");
    }

    [Fact]
    public void LetTheNameBeTypedFreelyWithoutSuggestions()
    {
        var cut = Render<SocialLinksManager>();

        cut.Find(".social-new").Click();

        cut.FindAll("datalist").ShouldBeEmpty();
        cut.Find("#social-name").HasAttribute("list").ShouldBeFalse();
    }

    [Fact]
    public void PreviewTheLinkAsTheFooterWillShowIt()
    {
        var cut = Render<SocialLinksManager>();
        cut.Find(".social-new").Click();
        cut.Find(".social-preview-link").ClassList.ShouldContain("is-empty");

        cut.Find("#social-name").Input("Instagram");
        cut.Find("#social-logo .media-picker-choose").Click();
        cut.FindAll(".media-picker-panel .media-thumb")[0].Click();
        cut.Find(".media-picker-confirm").Click();

        var preview = cut.Find(".social-preview-link");
        preview.ClassList.ShouldNotContain("is-empty");
        preview.TextContent.Trim().ShouldBe("Instagram");
        preview.QuerySelector("img")!.GetAttribute("src").ShouldBe(MediaUrls.For(2));
    }

    [Fact]
    public void ShowTheLogoInACompactSlot()
    {
        var cut = Render<SocialLinksManager>();

        cut.Find(".social-new").Click();

        cut.Find("#social-logo").ClassList.ShouldContain("is-compact");
    }

    [Fact]
    public void MarkTheRequiredFieldsWithAStar()
    {
        var cut = Render<SocialLinksManager>();

        cut.Find(".social-new").Click();

        cut.FindAll(".social-label .social-required").Select(s => s.TextContent).ShouldBe(["*", "*", "*"]);
        cut.Find(".social-panel-subtitle").TextContent.ShouldContain("Fields marked with * are required.");
        // a screen reader hears it on the inputs, not as a star
        cut.Find("#social-name").GetAttribute("aria-required").ShouldBe("true");
        cut.Find("#social-url").GetAttribute("aria-required").ShouldBe("true");
        cut.Markup.ShouldNotContain(">required<");
    }
}
