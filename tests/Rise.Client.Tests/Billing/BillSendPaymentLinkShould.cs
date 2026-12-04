using Ardalis.Result;
using Rise.Client.Common;
using Rise.Client.Tests.ExtraServices;
using Rise.Shared.Billing;
using Rise.Shared.ExtraServices;
using Rise.Shared.Identity;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Billing;

/// <summary>
/// e-mailing a payment link to the guest from the bill page, see Billing/Bill.razor
/// </summary>
public class BillSendPaymentLinkShould : BunitContext
{
    private readonly FakeBillingService _billingService = new();
    private readonly ToastService _toasts = new();

    public BillSendPaymentLinkShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IBillingService>(_billingService);
        Services.AddSingleton<IExtraServiceService>(new FakeExtraServiceService());
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
    }

    private IRenderedComponent<Bill> RenderPage()
        => Render<Bill>(p => p.Add(x => x.BookingId, 7));

    /// <summary>
    /// the open bill where the unpaid payment 2 has a Stripe link
    /// </summary>
    private static BillingDto.Bill WithOpenLink(DateTime? linkExpiresAt = null)
    {
        var bill = TestBills.Open();
        var payment = bill.Payments.Single(x => x.Id == 2);
        payment.CheckoutUrl = "https://checkout.stripe.com/c/pay/cs_test_open";
        payment.LinkExpiresAt = linkExpiresAt;
        return bill;
    }

    [Fact]
    public void SendTheLinkJustCreatedFromTheSheet()
    {
        var cut = RenderPage();
        cut.Find(".bill-create-payment-link").Click();
        cut.Find(".bill-payment-link-dialog form").Submit();

        cut.Find(".bill-sheet-send-link-btn").Click();

        var request = _billingService.SendPaymentLinkRequests.ShouldHaveSingleItem();
        request.BookingId.ShouldBe(7);
        request.PaymentId.ShouldBe(2);
        cut.FindAll(".bill-sheet-send-link-btn").ShouldBeEmpty();
        cut.Find(".bill-sheet-link-sent").TextContent.ShouldContain("E-mailed");
        _toasts.Items.ShouldHaveSingleItem().Kind.ShouldBe(FeedbackKind.Success);
    }

    [Fact]
    public void SendAnOpenLinkFromThePayments()
    {
        _billingService.BillAnswer = Result.Success(WithOpenLink());
        var cut = RenderPage();

        cut.Find(".bill-send-link").Click();

        _billingService.SendPaymentLinkRequests.ShouldHaveSingleItem().PaymentId.ShouldBe(2);
        cut.Find(".bill-link-sent").TextContent.ShouldContain("valid until");
    }

    [Fact]
    public void SayTheRoomsAreHeldWhenTheLinkHoldsThem()
    {
        var bill = WithOpenLink(DateTime.UtcNow.AddMinutes(10));
        bill.Payments.RemoveAll(x => x.IsPaid);
        bill.PaidAmount = 0m;
        bill.LinkHoldsRooms = true;
        _billingService.BillAnswer = Result.Success(bill);

        var cut = RenderPage();

        cut.Find(".bill-link-sent").TextContent.ShouldContain("rooms held until");
    }

    [Fact]
    public void NotSayTheRoomsAreHeldForAPayOnSiteBooking()
    {
        // nothing paid, but the server says the link doesn't hold the rooms, eg the guest pays on arrival
        var bill = WithOpenLink(DateTime.UtcNow.AddMinutes(10));
        bill.Payments.RemoveAll(x => x.IsPaid);
        bill.PaidAmount = 0m;
        bill.LinkHoldsRooms = false;
        _billingService.BillAnswer = Result.Success(bill);

        var cut = RenderPage();

        cut.Find(".bill-link-sent").TextContent.ShouldContain("valid until");
        cut.Find(".bill-link-sent").TextContent.ShouldNotContain("rooms held");
    }

    [Fact]
    public void KeepTheSendButtonsUsableWhenTheServerCantBeReached()
    {
        _billingService.BillAnswer = Result.Success(WithOpenLink());
        _billingService.SendPaymentLinkThrows = true;
        var cut = RenderPage();

        cut.Find(".bill-send-link").Click();

        _toasts.Items.ShouldHaveSingleItem().Kind.ShouldBe(FeedbackKind.Error);
        cut.Find(".bill-send-link").HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public void NotShowAnExpiredLinkAsSent()
    {
        _billingService.BillAnswer = Result.Success(WithOpenLink(DateTime.UtcNow.AddMinutes(-1)));

        var cut = RenderPage();

        cut.FindAll(".bill-link-sent").ShouldBeEmpty();
    }

    [Fact]
    public void ShowAToastWhenTheEmailCouldNotBeSent()
    {
        _billingService.BillAnswer = Result.Success(WithOpenLink());
        _billingService.SendPaymentLinkAnswer = Result.Error("The e-mail could not be sent, the rooms are not held. Please try again later.");
        var cut = RenderPage();

        cut.Find(".bill-send-link").Click();

        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Error);
        toast.Message.ShouldContain("could not be sent");
        cut.FindAll(".bill-link-sent").ShouldBeEmpty();
    }

    [Fact]
    public void NotOfferToSendTheLinkOfAClosedBill()
    {
        var bill = WithOpenLink();
        bill.SettledAt = DateTime.UtcNow;
        bill.Status = "Settled";
        _billingService.BillAnswer = Result.Success(bill);

        var cut = RenderPage();

        cut.FindAll(".bill-send-link").ShouldBeEmpty();
    }
}
