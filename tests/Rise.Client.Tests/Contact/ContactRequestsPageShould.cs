using Ardalis.Result;
using Rise.Client.Common;
using Rise.Shared.Contact;
using Rise.Shared.Identity;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Contact;

/// <summary>
/// bUnit tests for the admin contact requests page (<see cref="ContactRequests"/>).
/// </summary>
public class ContactRequestsPageShould : BunitContext
{
    private readonly FakeContactAdminService _service = new();
    private readonly ToastService _toasts = new();

    public ContactRequestsPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IContactAdminService>(_service);
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ListContactRequestsWithUnreadBadgeAndSenderDetails()
    {
        var cut = Render<ContactRequests>();

        var cards = cut.FindAll(".contact-request-card");
        cards.Count.ShouldBe(2);
        cards[0].ClassList.ShouldContain("is-unread");
        cards[0].QuerySelector(".contact-request-new")!.TextContent.ShouldBe("New");
        cards[0].QuerySelector(".contact-request-subject")!.TextContent.ShouldBe("Late arrival possibility");
        cards[0].QuerySelector(".contact-request-name")!.TextContent.ShouldBe("Claire Laurent");
        cards[0].QuerySelector(".contact-request-email")!.TextContent.ShouldBe("claire@example.com");
        cards[0].QuerySelector(".contact-request-phone")!.TextContent.ShouldBe("+33 6 45 78 90 12");
        cards[0].QuerySelector(".contact-request-message")!.TextContent.ShouldBe("Can we check in around 21:30?");
        cards[0].QuerySelector(".contact-mark-read").ShouldNotBeNull();

        cards[1].ClassList.ShouldNotContain("is-unread");
        cards[1].QuerySelector(".contact-request-new").ShouldBeNull();
        cards[1].QuerySelector(".contact-request-read")!.TextContent.ShouldBe("Read");
        cards[1].QuerySelector(".contact-mark-read").ShouldBeNull();
        cards[1].QuerySelector(".contact-request-phone").ShouldBeNull();
    }

    [Fact]
    public void MarkUnreadRequestAsReadAndRefreshList()
    {
        var cut = Render<ContactRequests>();

        cut.Find(".contact-mark-read").Click();

        _service.MarkedRead.ShouldBe([1]);
        cut.FindAll(".contact-request-new").ShouldBeEmpty();
        cut.FindAll(".contact-mark-read").ShouldBeEmpty();
        cut.FindAll(".contact-request-read").Count.ShouldBe(2);
    }

    [Fact]
    public void ShowErrorWhenMarkingAsReadFails()
    {
        _service.MarkReadAnswer = Result.Error("Failed to mark read.");
        var cut = Render<ContactRequests>();

        cut.Find(".contact-mark-read").Click();

        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Error);
        toast.Message.ShouldBe("Failed to mark read.");
        cut.FindAll(".contact-request-new").Count.ShouldBe(1);
    }

    [Fact]
    public void ShowEmptyStateWhenNoContactRequestsExist()
    {
        _service.Items.Clear();

        var cut = Render<ContactRequests>();

        cut.Find(".contact-admin-empty").TextContent.ShouldContain("No contact requests yet.");
        cut.FindAll(".contact-request-card").ShouldBeEmpty();
    }

    [Fact]
    public void ShowErrorAndHideEmptyStateWhenLoadingFails()
    {
        _service.IndexAnswer = Result.Error("unavailable");

        var cut = Render<ContactRequests>();

        cut.Find(".inline-alert-message").TextContent.ShouldBe("The contact requests could not be loaded.");
        cut.FindAll(".contact-admin-empty").ShouldBeEmpty();
        cut.FindAll(".contact-request-card").ShouldBeEmpty();
    }

    [Fact]
    public void AskConfirmationBeforeDeletingAndAllowKeeping()
    {
        var cut = Render<ContactRequests>();

        cut.FindAll(".contact-delete")[0].Click();

        cut.Find(".contact-admin-confirm").TextContent.ShouldBe("Permanently delete this request?");
        _service.Deleted.ShouldBeEmpty();

        cut.Find(".contact-delete-cancel").Click();

        cut.FindAll(".contact-admin-confirm").ShouldBeEmpty();
        _service.Deleted.ShouldBeEmpty();
    }

    [Fact]
    public void DeleteContactRequestAfterConfirmation()
    {
        var cut = Render<ContactRequests>();

        cut.FindAll(".contact-delete")[0].Click();
        cut.Find(".contact-delete-confirm").Click();

        _service.Deleted.ShouldBe([1]);
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Success);
        toast.Message.ShouldBe("Contact request deleted.");
        cut.FindAll(".contact-request-card").Count.ShouldBe(1);
    }

    [Fact]
    public void ShowErrorWhenDeletingContactRequestFails()
    {
        _service.DeleteAnswer = Result.Error("Cannot delete request right now.");
        var cut = Render<ContactRequests>();

        cut.FindAll(".contact-delete")[0].Click();
        cut.Find(".contact-delete-confirm").Click();

        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Error);
        toast.Message.ShouldBe("Cannot delete request right now.");
        cut.FindAll(".contact-request-card").Count.ShouldBe(2);
    }
}
