using Ardalis.Result;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Rise.Client.Common;
using Rise.Shared.Identity;
using Rise.Shared.RefundPolicies;
using Shouldly;
using Xunit;
using Xunit.Abstractions;

namespace Rise.Client.RefundPolicies;

public class PoliciesPageShould : BunitContext
{
    private readonly FakeRefundPolicyService _service = new();
    private readonly ToastService _toasts = new();

    public PoliciesPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IRefundPolicyService>(_service);
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
    }

    // the Delete button of a row, the 2nd button next to Edit
    private static AngleSharp.Dom.IElement DeleteButton(IRenderedComponent<Policies> cut, int row)
        => cut.FindAll(".policy-table tbody tr")[row].QuerySelectorAll(".policy-actions button")[1];

    [Fact]
    public void ListThePoliciesWithTheirRulesAndUsage()
    {
        var cut = Render<Policies>();

        var rows = cut.FindAll(".policy-table tbody tr");
        rows.Count.ShouldBe(2);
        rows[0].TextContent.ShouldContain("Flexible");
        rows[0].TextContent.ShouldContain("100% up to 30 days before arrival");
        rows[0].TextContent.ShouldContain("50% up to 7 days before arrival");
        rows[0].TextContent.ShouldContain("1 rate");
        rows[1].TextContent.ShouldContain("Not in use");
    }

    [Fact]
    public void ShowAnEmptyStateWithoutPolicies()
    {
        _service.IndexAnswer = Result.Success(new RefundPolicyResponse.Index { Policies = [] });

        var cut = Render<Policies>();

        cut.Find(".policy-muted").TextContent.ShouldContain("No policies yet");
        cut.FindAll(".policy-table").ShouldBeEmpty();
    }

    /// <summary>
    /// ! a policy used by a rate can't be deleted, the button is disabled
    /// </summary>
    [Fact]
    public void DisableDeleteForAPolicyInUse()
    {
        var cut = Render<Policies>();

        DeleteButton(cut, 0).HasAttribute("disabled").ShouldBeTrue();
        DeleteButton(cut, 1).HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public void AskForConfirmationBeforeDeleting()
    {
        var cut = Render<Policies>();

        DeleteButton(cut, 1).Click();

        _service.DeleteRequests.ShouldBeEmpty();
        cut.FindAll(".policy-table tbody tr")[1].TextContent.ShouldContain("Confirm delete");
    }

    [Fact]
    public void DeleteAnUnusedPolicyAfterConfirmation()
    {
        var cut = Render<Policies>();
        DeleteButton(cut, 1).Click();

        cut.FindAll(".policy-table tbody tr")[1].QuerySelector(".policy-actions button")!.Click();

        _service.DeleteRequests.ShouldBe([2]);
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("Policy 'Strict' was deleted.");
        _service.IndexCalls.ShouldBe(2);
    }

    /// <summary>
    /// eg a rate picked the policy in another tab since the page was loaded
    /// </summary>
    [Fact]
    public void ShowTheReasonWhenTheServerRefusesTheDelete()
    {
        _service.DeleteAnswer = Result.Conflict("'Strict' is still used by 1 rate(s) and cannot be deleted.");
        var cut = Render<Policies>();
        DeleteButton(cut, 1).Click();

        cut.FindAll(".policy-table tbody tr")[1].QuerySelector(".policy-actions button")!.Click();

        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Error);
        toast.Message.ShouldContain("still used by 1 rate(s)");
    }

    [Fact]
    public void CreateAPolicyWithTheClientRulesByDefault()
    {
        var cut = Render<Policies>();
        cut.Find(".policy-page-heading button").Click();

        cut.Find("#policy-full-refund-days").GetAttribute("value").ShouldBe("30");
        cut.Find("#policy-partial-refund-days").GetAttribute("value").ShouldBe("7");
        cut.Find("#policy-partial-refund-percent").GetAttribute("value").ShouldBe("50");

        cut.Find("#policy-name").Change("Semi-flexible");
        cut.Find("#policy-full-refund-days").Change("21");
        cut.Find(".policy-panel form").Submit();

        var request = _service.CreateRequests.ShouldHaveSingleItem();
        request.Name.ShouldBe("Semi-flexible");
        request.FullRefundDays.ShouldBe(21);
        request.PartialRefundDays.ShouldBe(7);
        request.PartialRefundPercent.ShouldBe(50);
        cut.FindAll(".policy-panel").ShouldBeEmpty();
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("Policy 'Semi-flexible' was created.");
    }

    [Fact]
    public void PreviewTheRulesForTheGuest()
    {
        var cut = Render<Policies>();
        cut.Find(".policy-page-heading button").Click();

        cut.Find("#policy-partial-refund-percent").Change("25");

        cut.Find(".policy-preview").TextContent.ShouldContain("25% refund up to 7 days before");
    }

    [Fact]
    public void NotSendAPolicyWithAFullPeriodShorterThanThePartialOne()
    {
        var cut = Render<Policies>();
        cut.Find(".policy-page-heading button").Click();
        cut.Find("#policy-name").Change("Broken");
        cut.Find("#policy-full-refund-days").Change("5");

        cut.Find(".policy-panel form").Submit();

        cut.Find(".policy-panel .help").TextContent.ShouldContain("The full refund period must be longer than the partial one.");
        _service.CreateRequests.ShouldBeEmpty();
    }

    [Fact]
    public void KeepTheFormOpenWhenTheNameIsAlreadyUsed()
    {
        _service.CreateAnswer = Result.Conflict("A policy named 'Flexible' already exists.");
        var cut = Render<Policies>();
        cut.Find(".policy-page-heading button").Click();
        cut.Find("#policy-name").Change("Flexible");

        cut.Find(".policy-panel form").Submit();

        cut.Find(".policy-panel .inline-alert").TextContent.ShouldContain("A policy named 'Flexible' already exists.");
    }

    [Fact]
    public void EditAPolicyPrefilledWithItsRules()
    {
        var cut = Render<Policies>();
        cut.FindAll(".policy-table tbody tr")[1].QuerySelector(".policy-actions button")!.Click();

        cut.Find("#policy-name").GetAttribute("value").ShouldBe("Strict");
        cut.Find("#policy-full-refund-days").GetAttribute("value").ShouldBe("14");
        cut.Find("#policy-partial-refund-percent").Change("30");
        cut.Find(".policy-panel form").Submit();

        var request = _service.EditRequests.ShouldHaveSingleItem();
        request.Id.ShouldBe(2);
        request.PartialRefundPercent.ShouldBe(30);
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("Policy 'Strict' was updated.");
    }
}
