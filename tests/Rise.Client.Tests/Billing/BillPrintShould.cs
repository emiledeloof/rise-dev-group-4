using Ardalis.Result;
using Rise.Client.Common;
using Rise.Client.Tests.ExtraServices;
using Rise.Shared.Billing;
using Rise.Shared.ExtraServices;
using Rise.Shared.Identity;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Billing;

/// <summary>tests the VAT details switch next to the print button of the bill page</summary>
public class BillPrintShould : BunitContext
{
    private readonly FakeBillingService _billingService = new();

    public BillPrintShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IBillingService>(_billingService);
        Services.AddSingleton<IExtraServiceService>(new FakeExtraServiceService());
        Services.AddSingleton(new ToastService());
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
    }

    private IRenderedComponent<Bill> RenderPage()
        => Render<Bill>(p => p.Add(x => x.BookingId, 7));

    private static BillingDto.Bill BillWithVatSetting(bool isVatEnabled)
    {
        var bill = TestBills.Open();
        bill.IsVatEnabled = isVatEnabled;
        return bill;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PresetTheVatSwitchFromTheSettings(bool isVatEnabled)
    {
        _billingService.BillAnswer = Result.Success(BillWithVatSetting(isVatEnabled));

        var cut = RenderPage();

        cut.Find(".bill-vat-toggle input").HasAttribute("checked").ShouldBe(isVatEnabled);
        cut.Find(".bill-print").GetAttribute("href")
            .ShouldBe($"/api/bookings/7/bill/pdf?withVat={(isVatEnabled ? "true" : "false")}");
    }

    [Fact]
    public void LinkToThePdfWithoutVatDetailsAfterSwitchingOff()
    {
        _billingService.BillAnswer = Result.Success(BillWithVatSetting(true));
        var cut = RenderPage();

        cut.Find(".bill-vat-toggle input").Change(false);

        cut.Find(".bill-print").GetAttribute("href").ShouldBe("/api/bookings/7/bill/pdf?withVat=false");
    }

    [Fact]
    public void LinkToThePdfWithVatDetailsAfterSwitchingBackOn()
    {
        _billingService.BillAnswer = Result.Success(BillWithVatSetting(true));
        var cut = RenderPage();

        cut.Find(".bill-vat-toggle input").Change(false);
        cut.Find(".bill-vat-toggle input").Change(true);

        cut.Find(".bill-print").GetAttribute("href").ShouldBe("/api/bookings/7/bill/pdf?withVat=true");
    }

    // with VAT off in the settings a bill can't be printed with VAT
    [Fact]
    public void GreyOutTheVatSwitchWhenVatIsOff()
    {
        _billingService.BillAnswer = Result.Success(BillWithVatSetting(false));

        var cut = RenderPage();

        cut.Find(".bill-vat-field").ClassList.ShouldContain("is-disabled");
        var input = cut.Find(".bill-vat-toggle input");
        input.HasAttribute("disabled").ShouldBeTrue();
        input.GetAttribute("aria-describedby").ShouldBe("bill-vat-off-hint");
        cut.Find("#bill-vat-off-hint").TextContent.ShouldContain("VAT is not activated");
        cut.Find(".bill-print").GetAttribute("href").ShouldBe("/api/bookings/7/bill/pdf?withVat=false");
    }

    [Fact]
    public void ShowNoHovercardWhenVatIsOn()
    {
        _billingService.BillAnswer = Result.Success(BillWithVatSetting(true));

        var cut = RenderPage();

        cut.Find(".bill-vat-toggle input").HasAttribute("disabled").ShouldBeFalse();
        cut.FindAll(".bill-hovercard").ShouldBeEmpty();
    }
}
