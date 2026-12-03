using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Rise.Client.Common;
using Rise.Client.ExtraServices;
using Rise.Shared.ExtraServices;
using Rise.Shared.Identity;
using Shouldly;
using Xunit;
using Xunit.Abstractions;

namespace Rise.Client.Tests.ExtraServices;

public class ExtraServicesPageShould : BunitContext
{
    private readonly FakeExtraServiceService _service = new();
    private readonly ToastService _toasts = new();

    public ExtraServicesPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IExtraServiceService>(_service);
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
    }

    [Fact]
    public void DisplayExtraServicesList()
    {
        var cut = Render<Rise.Client.ExtraServices.ExtraServices>();

        var rows = cut.FindAll(".service-table tbody tr");
        rows.Count.ShouldBe(2);

        rows[0].TextContent.ShouldContain("Breakfast");
        rows[0].TextContent.ShouldContain("Morning buffet");
        rows[0].TextContent.ShouldContain("per person");
        rows[0].TextContent.ShouldContain("Active");

        rows[1].TextContent.ShouldContain("Extra Cleaning");
        rows[1].TextContent.ShouldContain("per booking");
        rows[1].TextContent.ShouldContain("Inactive");
    }

    [Fact]
    public void OpenCreateFormWhenButtonClicked()
    {
        var cut = Render<Rise.Client.ExtraServices.ExtraServices>();

        cut.Find(".service-heading button").Click();

        cut.Find(".service-panel").ShouldNotBeNull();
        cut.Find("#service-form-heading").TextContent.ShouldBe("New extra service");
    }

    [Fact]
    public async Task ToggleServiceActiveStatus()
    {
        var cut = Render<Rise.Client.ExtraServices.ExtraServices>();

        var toggle = cut.Find("input[role='switch'][aria-label='Deactivate Breakfast']");
        await cut.InvokeAsync(() => toggle.Change(false));

        _service.Services.First(s => s.Name == "Breakfast").IsActive.ShouldBeFalse();
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Success);
        toast.Message.ShouldBe("Extra service 'Breakfast' deactivated.");
        cut.Find(".service-table tbody tr:first-child").ClassList.ShouldContain("is-inactive");
    }

    [Fact]
    public void OpenEditFormWhenEditButtonClicked()
    {
        var cut = Render<Rise.Client.ExtraServices.ExtraServices>();

        cut.FindButtons("Edit")[0].Click();

        cut.Find(".service-panel").ShouldNotBeNull();
        cut.Find("#service-form-heading").TextContent.ShouldBe("Edit extra service");
        cut.Find("input[role='switch'][aria-label='Active (available for bookings and rates)']").ShouldNotBeNull();
    }

    [Fact]
    public void ShowTheVatOfEachService()
    {
        var cut = Render<Rise.Client.ExtraServices.ExtraServices>();

        var rows = cut.FindAll(".service-table tbody tr");
        rows[0].TextContent.ShouldContain("10 %");
        rows[1].TextContent.ShouldContain("22 %");
    }

    [Fact]
    public void OfferTheManagedVatRatesInTheForm()
    {
        var cut = Render<Rise.Client.ExtraServices.ExtraServices>();

        cut.Find(".service-heading button").Click();

        cut.FindAll("#service-vat option").Select(x => x.TextContent)
            .ShouldBe(["22 % · Aliquota ordinaria", "10 % · Aliquota ridotta", "5 % · Aliquota ridotta", "4 % · Aliquota minima", "0 % · Esente"]);
        // the standard rate is picked for a new service
        cut.Find("#service-vat").GetAttribute("value").ShouldBe("22");
    }

    [Fact]
    public void CreateAServiceWithThePickedVatRate()
    {
        var cut = Render<Rise.Client.ExtraServices.ExtraServices>();
        cut.Find(".service-heading button").Click();

        cut.Find("#service-name").Change("Wine tasting");
        cut.Find("#service-vat").Change("10");
        cut.Find(".service-panel form").Submit();

        _service.LastCreate.ShouldNotBeNull().VatPercentage.ShouldBe(10m);
    }

    [Fact]
    public void PrefillTheVatRateWhenEditing()
    {
        var cut = Render<Rise.Client.ExtraServices.ExtraServices>();

        cut.FindButtons("Edit")[0].Click();

        cut.Find("#service-vat").GetAttribute("value").ShouldBe("10");
    }
}
