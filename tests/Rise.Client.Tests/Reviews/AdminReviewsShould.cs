using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Rise.Client.Common;
using Rise.Shared.Identity;
using Rise.Shared.Reviews;
using Shouldly;

namespace Rise.Client.Reviews;

/// <summary>
/// tests for the admin reviews page, see Reviews/AdminReviews.razor
/// </summary>
public class AdminReviewsShould : BunitContext
{
    private readonly FakeReviewService _reviewService = new();
    private readonly ToastService _toasts = new();

    public AdminReviewsShould()
    {
        Services.AddSingleton<IReviewService>(_reviewService);
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
        // the dialog takes the focus through js
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private static AngleSharp.Dom.IElement Switch(IRenderedComponent<AdminReviews> cut, int index)
        => cut.FindAll(".review-admin-card")[index].QuerySelector(".review-admin-switch input")!;

    [Fact]
    public void ListAllReviewsWithTheNameOfTheGuest()
    {
        var cut = Render<AdminReviews>();

        var cards = cut.FindAll(".review-admin-card");
        cards.Count.ShouldBe(2);
        cut.FindAll(".review-admin-name").Select(x => x.TextContent).ShouldBe(["Guest 1", "Guest 2"]);
        cards[0].QuerySelector(".review-admin-text")!.TextContent.ShouldBe("Review text 1.");
    }

    [Fact]
    public void ShowTheSwitchOffForAHiddenReview()
    {
        var cut = Render<AdminReviews>();

        Switch(cut, 0).HasAttribute("checked").ShouldBeTrue();
        Switch(cut, 1).HasAttribute("checked").ShouldBeFalse();
        cut.FindAll(".review-admin-card")[1].ClassList.ShouldContain("is-unpublished");
    }

    [Fact]
    public void HideAReviewWithTheSwitch()
    {
        var cut = Render<AdminReviews>();

        Switch(cut, 0).Change(false);

        _reviewService.Unpublished.ShouldBe([1]);
        cut.FindAll(".review-admin-card").ShouldAllBe(card => card.ClassList.Contains("is-unpublished"));
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Success);
        toast.Message.ShouldContain("hidden");
    }

    [Fact]
    public void ShowAReviewWithTheSwitch()
    {
        var cut = Render<AdminReviews>();

        Switch(cut, 1).Change(true);

        _reviewService.Published.ShouldBe([2]);
        cut.FindAll(".review-admin-card")[1].ClassList.ShouldNotContain("is-unpublished");
    }

    [Fact]
    public void KeepTheSwitchWhenTheServerRefuses()
    {
        _reviewService.ChangeError = "Review with id '1' was not found.";
        var cut = Render<AdminReviews>();

        Switch(cut, 0).Change(false);

        Switch(cut, 0).HasAttribute("checked").ShouldBeTrue();
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Error);
        toast.Message.ShouldContain("not found");
    }

    [Fact]
    public void OnlyDeleteAfterConfirming()
    {
        var cut = Render<AdminReviews>();

        cut.FindAll(".review-admin-delete")[0].Click();

        _reviewService.Deleted.ShouldBeEmpty();
        cut.Find("#review-delete-heading").TextContent.ShouldContain("Guest 1");

        cut.Find(".review-delete-confirm").Click();

        _reviewService.Deleted.ShouldBe([1]);
        cut.FindAll(".review-admin-name").Select(x => x.TextContent).ShouldBe(["Guest 2"]);
        cut.FindAll("#review-delete-heading").ShouldBeEmpty();
    }

    [Fact]
    public void RemoveTheDeletedReviewWhenTheListReloadedWhileTheDialogWasOpen()
    {
        _reviewService.AdminReviews = [FakeReviewService.AdminReview(1), FakeReviewService.AdminReview(2), FakeReviewService.AdminReview(3)];
        var cut = Render<AdminReviews>();

        cut.FindAll(".review-admin-delete")[0].Click();
        // the switch of an other review reloads the list, its objects are new
        Switch(cut, 1).Change(false);
        cut.Find(".review-delete-confirm").Click();

        _reviewService.Deleted.ShouldBe([1]);
        cut.FindAll(".review-admin-name").Select(x => x.TextContent).ShouldBe(["Guest 3", "Guest 2"]);
    }

    [Fact]
    public void KeepTheReviewWhenTheDeleteIsCancelled()
    {
        var cut = Render<AdminReviews>();

        cut.FindAll(".review-admin-delete")[0].Click();
        cut.Find(".review-delete-cancel").Click();

        _reviewService.Deleted.ShouldBeEmpty();
        cut.FindAll(".review-admin-card").Count.ShouldBe(2);
    }

    [Fact]
    public void TellThatAGoogleReviewStaysOnGoogle()
    {
        _reviewService.AdminReviews = [FakeReviewService.AdminReview(1, source: ReviewDto.Origin.Google)];
        var cut = Render<AdminReviews>();

        cut.Find(".review-admin-delete").Click();

        cut.Find(".review-delete-panel").TextContent.ShouldContain("It stays on Google");
    }

    [Fact]
    public void TellThatTheGuestCantReviewTheStayAgain()
    {
        _reviewService.AdminReviews = [FakeReviewService.AdminReview(1, bookingNumber: "20261012-SVM-000042")];
        var cut = Render<AdminReviews>();

        cut.Find(".review-admin-delete").Click();

        cut.Find(".review-delete-panel").TextContent.ShouldContain("The guest can't write a new review of this stay.");
    }

    [Fact]
    public void ShowAllReviewsInOneListWithTheHiddenOnesAtTheBack()
    {
        _reviewService.AdminReviews =
        [
            FakeReviewService.AdminReview(1, isPublished: false),
            FakeReviewService.AdminReview(2),
            FakeReviewService.AdminReview(3),
        ];

        var cut = Render<AdminReviews>();

        cut.FindAll(".review-admin-name").Select(x => x.TextContent).ShouldBe(["Guest 2", "Guest 3", "Guest 1"]);
        cut.FindAll(".review-admin-card")[2].QuerySelector(".review-admin-hidden-badge").ShouldNotBeNull();
        cut.FindAll(".review-admin-filter-btn").ShouldBeEmpty();
        // one list, no separate section for the hidden ones
        cut.FindAll(".review-admin-list").ShouldHaveSingleItem();
        cut.FindAll(".review-admin-card")[2].ClassList.ShouldContain("is-unpublished");
    }

    [Fact]
    public void MoveAHiddenReviewToTheBack()
    {
        _reviewService.AdminReviews = [FakeReviewService.AdminReview(1), FakeReviewService.AdminReview(2)];
        var cut = Render<AdminReviews>();

        Switch(cut, 0).Change(false);

        cut.FindAll(".review-admin-name").Select(x => x.TextContent).ShouldBe(["Guest 2", "Guest 1"]);
        // still in the same list, at the back
        cut.FindAll(".review-admin-card").Count.ShouldBe(2);
        var moved = cut.FindAll(".review-admin-card")[1];
        moved.ClassList.ShouldContain("is-unpublished");
        // highlighted at its new place, so the admin sees where it went
        moved.ClassList.ShouldContain("is-moved");
        // ! never the bulma helper class, it hides the card with display:none
        moved.ClassList.ShouldNotContain("is-hidden");
    }

    [Fact]
    public void TellWhenAHiddenReviewMovedPastTheLoadedReviews()
    {
        _reviewService.AdminReviews = Enumerable.Range(1, 30).Select(id => FakeReviewService.AdminReview(id)).ToList();
        var cut = Render<AdminReviews>();

        Switch(cut, 0).Change(false);

        cut.FindAll(".review-admin-card").Count.ShouldBe(20);
        cut.FindAll(".review-admin-name").Select(x => x.TextContent).ShouldNotContain("Guest 1");
        cut.FindAll(".review-admin-card.is-moved").ShouldBeEmpty();
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("load more to see it");
    }

    [Fact]
    public void BringAReviewBackWhenItIsSwitchedOnAgain()
    {
        _reviewService.AdminReviews = [FakeReviewService.AdminReview(1, isPublished: false), FakeReviewService.AdminReview(2)];
        var cut = Render<AdminReviews>();

        Switch(cut, 1).Change(true);

        cut.FindAll(".review-admin-name").Select(x => x.TextContent).ShouldBe(["Guest 1", "Guest 2"]);
        cut.FindAll(".review-admin-card.is-unpublished").ShouldBeEmpty();
        cut.FindAll(".review-admin-card")[0].ClassList.ShouldContain("is-moved");
    }

    [Fact]
    public void LoadTheNextPage()
    {
        _reviewService.AdminReviews = Enumerable.Range(1, 25).Select(id => FakeReviewService.AdminReview(id)).ToList();
        var cut = Render<AdminReviews>();
        cut.FindAll(".review-admin-card").Count.ShouldBe(20);

        cut.FindAll("button").Single(b => b.TextContent.Contains("Load more")).Click();

        _reviewService.AdminRequests[^1].Skip.ShouldBe(20);
        cut.FindAll(".review-admin-card").Count.ShouldBe(25);
        cut.FindAll("button").ShouldNotContain(b => b.TextContent.Contains("Load more"));
    }

    [Fact]
    public void FoldALongReview()
    {
        _reviewService.AdminReviews = [FakeReviewService.AdminReview(1, text: new string('a', 300))];
        var cut = Render<AdminReviews>();

        cut.Find(".review-admin-text").ClassList.ShouldContain("is-clamped");

        cut.Find(".review-admin-more").Click();

        cut.Find(".review-admin-text").ClassList.ShouldNotContain("is-clamped");
    }

    [Fact]
    public void ShowAnErrorWhenTheReviewsCannotBeLoaded()
    {
        _reviewService.Error = "The server could not be reached.";

        var cut = Render<AdminReviews>();

        cut.Find(".inline-alert.is-error").TextContent.ShouldContain("could not be loaded");
        cut.FindAll(".review-admin-empty").ShouldBeEmpty();
    }

    [Fact]
    public void ShowAnEmptyState()
    {
        _reviewService.AdminReviews = [];

        var cut = Render<AdminReviews>();

        cut.Find(".review-admin-empty").TextContent.ShouldContain("No reviews yet");
    }

    [Fact]
    public void ShowTheBookingOfAGuestReview()
    {
        _reviewService.AdminReviews = [FakeReviewService.AdminReview(1, isPublished: false, bookingNumber: "20261012-SVM-000042")];

        var cut = Render<AdminReviews>();

        cut.Find(".review-admin-source").TextContent.ShouldBe("Guest");
        cut.Find(".review-admin-booking").TextContent.ShouldContain("20261012-SVM-000042");
    }
}
