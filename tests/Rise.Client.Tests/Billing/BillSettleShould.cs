using Ardalis.Result;
using Rise.Client.Common;
using Rise.Client.Tests.ExtraServices;
using Rise.Shared.Billing;
using Rise.Shared.ExtraServices;
using Rise.Shared.Identity;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Billing;

/// <summary>tests the settle and print buttons of the bill page</summary>
public class BillSettleShould : BunitContext
{
    private readonly FakeBillingService _billingService = new();
    private readonly ToastService _toasts = new();

    public BillSettleShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IBillingService>(_billingService);
        Services.AddSingleton<IExtraServiceService>(new FakeExtraServiceService());
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
    }

    private IRenderedComponent<Bill> RenderPage()
        => Render<Bill>(p => p.Add(x => x.BookingId, 7));

    [Fact]
    public void WarnAboutTheOpenBalanceBeforeSettling()
    {
        var cut = RenderPage();

        cut.Find(".bill-settle").Click();

        cut.Find(".bill-settle-confirm").TextContent.ShouldContain("€146.00 is still outstanding");
        _billingService.SettleRequests.ShouldBeEmpty();
    }

    [Fact]
    public void SettleAndShowTheClosedBill()
    {
        _billingService.ChangeAnswer = Result.Success(TestBills.Settled());
        var cut = RenderPage();

        cut.Find(".bill-settle").Click();
        cut.FindAll(".bill-settle-buttons button").Last().Click();

        _billingService.SettleRequests.ShouldHaveSingleItem().BookingId.ShouldBe(7);
        cut.Find(".bill-settled-banner").TextContent.ShouldContain("this bill is closed");
        cut.FindAll(".bill-settle").ShouldBeEmpty();
        cut.FindAll(".bill-line-actions").ShouldBeEmpty();
    }

    // a settled bill is closed, payments are recorded before settling
    [Fact]
    public void HideThePaymentActionsOfASettledBill()
    {
        var bill = TestBills.WithCashPayment();
        bill.SettledAt = new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc);
        _billingService.BillAnswer = Result.Success(bill);

        var cut = RenderPage();

        cut.FindAll(".bill-record-payment").ShouldBeEmpty();
        cut.FindAll(".bill-delete-payment").ShouldBeEmpty();
    }

    [Fact]
    public void ShowWhyTheServerRefusedTheSettlement()
    {
        _billingService.ChangeAnswer = Result.Conflict("Booking 20261004-SVM-000007 is already settled.");
        var cut = RenderPage();

        cut.Find(".bill-settle").Click();
        cut.FindAll(".bill-settle-buttons button").Last().Click();

        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("Booking 20261004-SVM-000007 is already settled.");
    }

    [Fact]
    public void LinkToThePdfOfTheBillInANewTab()
    {
        var cut = RenderPage();

        var link = cut.Find(".bill-print");

        link.GetAttribute("href").ShouldBe("/api/bookings/7/bill/pdf?withVat=true");
        link.GetAttribute("target").ShouldBe("_blank");
    }

    [Fact]
    public void ReopenASettledBillAfterConfirming()
    {
        _billingService.BillAnswer = Result.Success(TestBills.Settled());
        var cut = RenderPage();

        cut.Find(".bill-undo-settlement").Click();
        cut.FindAll(".bill-undo-settlement-confirm button").Last().Click();

        _billingService.UndoSettlementRequests.ShouldHaveSingleItem().BookingId.ShouldBe(7);
        cut.FindAll(".bill-settled-banner").ShouldBeEmpty();
        cut.Find(".bill-settle").ShouldNotBeNull();
    }

    [Fact]
    public void KeepTheBillSettledWhenTheAdminChangesTheirMind()
    {
        _billingService.BillAnswer = Result.Success(TestBills.Settled());
        var cut = RenderPage();

        cut.Find(".bill-undo-settlement").Click();
        cut.FindAll(".bill-undo-settlement-confirm button").First().Click();

        _billingService.UndoSettlementRequests.ShouldBeEmpty();
        cut.Find(".bill-settled-banner").ShouldNotBeNull();
        cut.FindAll(".bill-undo-settlement-confirm").ShouldBeEmpty();
        cut.Find(".bill-undo-settlement").ShouldNotBeNull();
    }

    [Fact]
    public void ShowWhyTheServerRefusedToUndoTheSettlement()
    {
        _billingService.BillAnswer = Result.Success(TestBills.Settled());
        _billingService.ChangeAnswer = Result.Conflict("Booking 20261004-SVM-000007 is not settled, there is no settlement to undo.");
        var cut = RenderPage();

        cut.Find(".bill-undo-settlement").Click();
        cut.FindAll(".bill-undo-settlement-confirm button").Last().Click();

        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("there is no settlement to undo");
    }

    [Fact]
    public void ShowNoUndoForAnOpenBill()
    {
        var cut = RenderPage();

        cut.FindAll(".bill-undo-settlement").ShouldBeEmpty();
    }

    [Fact]
    public void LinkToTheDuplicateOfASettledBill()
    {
        _billingService.BillAnswer = Result.Success(TestBills.Settled());

        var cut = RenderPage();

        var link = cut.Find(".bill-print-duplicate");
        link.GetAttribute("href").ShouldBe("/api/bookings/7/bill/pdf/duplicate");
        link.GetAttribute("target").ShouldBe("_blank");
    }

    [Fact]
    public void ShowNoDuplicateForAnOpenBill()
    {
        var cut = RenderPage();

        cut.FindAll(".bill-print-duplicate").ShouldBeEmpty();
    }

    [Fact]
    public void ShowNoSettleOrPrintForACancelledBooking()
    {
        _billingService.BillAnswer = Result.Success(TestBills.Cancelled());

        var cut = RenderPage();

        cut.FindAll(".bill-actions").ShouldBeEmpty();
    }
}
