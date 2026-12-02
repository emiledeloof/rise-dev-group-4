using Ardalis.Result;
using Rise.Client.Common;
using Rise.Client.VatRates;
using Rise.Shared.Identity;
using Rise.Shared.VatRates;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Settings;

/// <summary>
/// tests for the admin VAT rates settings page, see Settings/VatRates.razor
/// </summary>
public class VatRatesPageShould : BunitContext
{
    private readonly FakeVatRateService _vatRateService = new();
    private readonly ToastService _toasts = new();

    public VatRatesPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IVatRateService>(_vatRateService);
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ListTheRates()
    {
        var cut = Render<VatRates>();

        var rows = cut.FindAll(".vat-table tbody tr");
        rows.Count.ShouldBe(5);
        rows[0].QuerySelector(".vat-percentage")!.TextContent.ShouldBe("22 %");
        rows[0].QuerySelector(".vat-name")!.TextContent.ShouldBe("Aliquota ordinaria");
        rows[4].QuerySelector(".vat-name")!.TextContent.ShouldBe("Esente");
    }

    [Fact]
    public void ShowAnErrorWhenTheRatesCannotBeLoaded()
    {
        _vatRateService.IndexAnswer = Result.Error("down");

        var cut = Render<VatRates>();

        cut.Find(".inline-alert-message").TextContent.ShouldBe("The VAT rates could not be loaded.");
        cut.FindAll(".vat-table tbody tr").ShouldBeEmpty();
    }

    [Fact]
    public void CreateARate()
    {
        var cut = Render<VatRates>();
        cut.Find(".vat-heading button").Click();

        cut.Find("#vat-percentage").Change("7.5");
        cut.Find("#vat-name").Change("Special");
        cut.Find(".vat-panel form").Submit();

        var request = _vatRateService.LastCreate.ShouldNotBeNull();
        request.Percentage.ShouldBe(7.5m);
        request.Name.ShouldBe("Special");
        cut.FindAll(".vat-panel").ShouldBeEmpty();
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("saved");
    }

    [Fact]
    public void NotCreateARateWithoutName()
    {
        var cut = Render<VatRates>();
        cut.Find(".vat-heading button").Click();

        cut.Find("#vat-percentage").Change("7");
        cut.Find(".vat-panel form").Submit();

        _vatRateService.LastCreate.ShouldBeNull();
        cut.Find(".vat-panel").TextContent.ShouldContain("A name is required.");
    }

    [Fact]
    public void KeepTheFormOpenWhenTheServerRefusesARate()
    {
        _vatRateService.CreateAnswer = Result.Conflict("A VAT rate of 22% already exists.");
        var cut = Render<VatRates>();
        cut.Find(".vat-heading button").Click();

        cut.Find("#vat-percentage").Change("22");
        cut.Find("#vat-name").Change("Again");
        cut.Find(".vat-panel form").Submit();

        cut.Find(".vat-panel [role='alert'] .inline-alert-message").TextContent.ShouldBe("A VAT rate of 22% already exists.");
    }

    [Fact]
    public void EditARate()
    {
        var cut = Render<VatRates>();

        cut.FindButtons("Edit")[1].Click();
        cut.Find("#vat-percentage").GetAttribute("value").ShouldBe("10");
        cut.Find("#vat-name").Change("Ridotta");
        cut.Find(".vat-panel form").Submit();

        var request = _vatRateService.LastEdit.ShouldNotBeNull();
        request.VatRateId.ShouldBe(2);
        request.Name.ShouldBe("Ridotta");
        request.Percentage.ShouldBe(10m);
    }

    [Fact]
    public void AskBeforeDeletingARate()
    {
        var cut = Render<VatRates>();

        cut.FindButtons("Delete")[3].Click();

        cut.FindAll(".vat-table tbody tr")[3].FindButton("Confirm delete").ShouldNotBeNull();
        _vatRateService.Deleted.ShouldBeEmpty();
    }

    [Fact]
    public void DeleteARateAfterTheConfirmation()
    {
        var cut = Render<VatRates>();

        cut.FindButtons("Delete")[3].Click();
        cut.FindButton("Confirm delete").Click();

        _vatRateService.Deleted.ShouldBe([4]);
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("VAT rate of 4 % deleted.");
    }

    [Fact]
    public void ShowWhyARateInUseCannotBeDeleted()
    {
        _vatRateService.DeleteAnswer = Result.Conflict("The VAT rate of 10% is still used by Breakfast. Pick an other rate there first.");
        var cut = Render<VatRates>();

        cut.FindButtons("Delete")[1].Click();
        cut.FindButton("Confirm delete").Click();

        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Error);
        toast.Message.ShouldContain("still used by Breakfast");
        cut.FindAll(".vat-table tbody tr").Count.ShouldBe(5);
    }
}
