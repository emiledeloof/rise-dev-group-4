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
/// Tests for the extra services on the admin bill page, see Billing/Bill.razor.
/// The bill is 3 nights for 2 guests, the catalogue has an active breakfast (per person per night) and an inactive cleaning.
/// </summary>
public class BillExtraServicesShould : BunitContext
{
    private readonly FakeBillingService _billingService = new();
    private readonly ToastService _toasts = new();
    private readonly FakeExtraServiceService _extraServiceService = new();

    public BillExtraServicesShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IBillingService>(_billingService);
        Services.AddSingleton<IExtraServiceService>(_extraServiceService);
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
    }

    private IRenderedComponent<Bill> RenderPage()
        => Render<Bill>(p => p.Add(x => x.BookingId, 7));

    // the open test bill with breakfast for 3 nights and 2 guests, 6 x 16.50 incl. 10 % VAT
    private static BillingDto.Bill WithBreakfast()
    {
        var bill = TestBills.Open();
        bill.ExtraServices =
        [
            new BillingDto.OtherServiceLine
            {
                Id = 21,
                Description = "Breakfast · 3 nights × 2 guests",
                Quantity = 6,
                UnitPrice = 16.50m,
                VatPercentage = 10m,
                Total = 99m,
            },
        ];
        bill.ExtraServicesTotal = 99m;
        return bill;
    }

    [Fact]
    public void ShowTheExtraServicesOfTheBooking()
    {
        _billingService.BillAnswer = Result.Success(WithBreakfast());

        var cut = RenderPage();

        cut.Find(".bill-extra-service-description").TextContent.ShouldBe("Breakfast · 3 nights × 2 guests");
        cut.Find(".bill-extra-service .bill-line-amount").TextContent.ShouldBe("€99.00");
        cut.Find(".bill-extra-services-total").TextContent.ShouldBe("€99.00");
        cut.FindAll(".bill-no-extra-services").ShouldBeEmpty();
        // the minibar stays with the other services
        cut.Find(".bill-extra-services").TextContent.ShouldNotContain("Minibar");
    }

    /// <summary>
    /// an extra comes from the catalogue, the admin deletes it to change it, only free lines can be edited
    /// </summary>
    [Fact]
    public void LetTheAdminDeleteButNotEditAnExtraService()
    {
        _billingService.BillAnswer = Result.Success(WithBreakfast());

        var cut = RenderPage();

        cut.FindAll(".bill-extra-service .bill-edit-line").ShouldBeEmpty();
        cut.Find(".bill-extra-service .bill-delete-line").Click();
        cut.Find(".bill-delete-yes").Click();

        _billingService.DeleteRequests.ShouldHaveSingleItem().LineId.ShouldBe(21);
    }

    [Fact]
    public void ShowAnEmptyStateWithoutExtraServices()
    {
        var cut = RenderPage();

        cut.Find(".bill-no-extra-services").TextContent.ShouldBe("No extra services booked.");
        cut.FindAll(".bill-extra-service").ShouldBeEmpty();
    }

    [Fact]
    public void AddAnExtraServiceAndShowTheSavedBill()
    {
        _billingService.ExtraServiceAnswer = Result.Success(WithBreakfast());
        var cut = RenderPage();

        cut.Find(".bill-add-extra").Click();
        cut.Find("#bill-extra-service").Change("1");
        cut.Find("#bill-extra-quantity").Change("3");
        cut.Find(".bill-extra-dialog form").Submit();

        var request = _billingService.AddExtraServiceRequests.ShouldHaveSingleItem();
        request.BookingId.ShouldBe(7);
        request.ExtraServiceId.ShouldBe(1);
        request.Quantity.ShouldBe(3);
        cut.FindAll(".bill-extra-dialog").ShouldBeEmpty();
        cut.Find(".bill-extra-service-description").TextContent.ShouldBe("Breakfast · 3 nights × 2 guests");
    }

    [Fact]
    public void OnlyOfferTheActiveExtraServices()
    {
        var cut = RenderPage();

        cut.Find(".bill-add-extra").Click();

        var options = cut.FindAll("#bill-extra-service option").Select(x => x.TextContent).ToList();
        options.ShouldContain(x => x.StartsWith("Breakfast"));
        options.ShouldNotContain(x => x.StartsWith("Extra Cleaning"));
    }

    /// <summary>
    /// breakfast is per night, a stay of 3 nights has at most 3
    /// </summary>
    [Fact]
    public void ExplainTheMostThatFitsTheStay()
    {
        var cut = RenderPage();

        cut.Find(".bill-add-extra").Click();
        cut.Find("#bill-extra-service").Change("1");

        cut.Find("label[for=bill-extra-quantity]").TextContent.ShouldBe("Nights");
        cut.Find(".bill-extra-max").TextContent.ShouldContain("At most 3");
    }

    [Fact]
    public void BlockSavingWithoutAnExtraService()
    {
        var cut = RenderPage();

        cut.Find(".bill-add-extra").Click();
        cut.Find(".bill-extra-dialog form").Submit();

        cut.Find(".bill-extra-dialog .help.is-danger").TextContent.ShouldBe("Please choose an extra service.");
        _billingService.AddExtraServiceRequests.ShouldBeEmpty();
    }

    [Fact]
    public void ShowWhyTheServerRefusedTheExtraService()
    {
        _billingService.ExtraServiceAnswer = Result.Invalid(
            new ValidationError(nameof(BillingRequest.AddExtraService.Quantity), "Breakfast can be added at most 3 times for this stay."));
        var cut = RenderPage();

        cut.Find(".bill-add-extra").Click();
        cut.Find("#bill-extra-service").Change("1");
        cut.Find(".bill-extra-dialog form").Submit();

        cut.Find(".inline-alert-message").TextContent.ShouldBe("Breakfast can be added at most 3 times for this stay.");
        cut.FindAll(".bill-extra-dialog").ShouldHaveSingleItem();
    }

    /// <summary>
    /// no made up extras when the catalogue has none, the admin is sent to the catalogue
    /// </summary>
    [Fact]
    public void ShowAnEmptyCatalogue()
    {
        _extraServiceService.Services.Clear();
        var cut = RenderPage();

        cut.Find(".bill-add-extra").Click();

        cut.Find(".bill-no-catalogue").TextContent.ShouldContain("There are no active extra services yet.");
        cut.FindAll("#bill-extra-service").ShouldBeEmpty();
        cut.Find(".bill-extra-save").HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public void HideTheAddButtonOnASettledBill()
    {
        _billingService.BillAnswer = Result.Success(TestBills.Settled());

        var cut = RenderPage();

        cut.FindAll(".bill-add-extra").ShouldBeEmpty();
    }
}
