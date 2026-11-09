using Ardalis.Result;
using Rise.Shared.Billing;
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
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator);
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
    public void LinkToThePdfWithVatDetailsAfterSwitchingOn()
    {
        _billingService.BillAnswer = Result.Success(BillWithVatSetting(false));
        var cut = RenderPage();

        cut.Find(".bill-vat-toggle input").Change(true);

        cut.Find(".bill-print").GetAttribute("href").ShouldBe("/api/bookings/7/bill/pdf?withVat=true");
    }
}
