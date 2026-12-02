using Ardalis.Result;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Rise.Client.Common;
using Rise.Shared.Amenities;
using Rise.Shared.Identity;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Amenities;

/// <summary>
/// tests for the admin amenities page, see Amenities/Amenities.razor
/// </summary>
public class AmenitiesPageShould : BunitContext
{
    private readonly FakeAmenityService _amenityService = new();
    private readonly ToastService _toasts = new();

    public AmenitiesPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IAmenityService>(_amenityService);
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
        // the navigation lock calls js to ask the browser before a reload
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    // opens the edit form of the wi-fi row
    private static void EditWifi(IRenderedComponent<Amenities> cut)
        => cut.FindAll(".amenity-table tbody tr")[1].QuerySelectorAll("button")[0].Click();

    [Fact]
    public void ListEveryAmenityWithItsStatusAndRoomTypes()
    {
        var cut = Render<Amenities>();

        var rows = cut.FindAll(".amenity-table tbody tr");
        rows.Count.ShouldBe(2);
        rows[0].ClassList.ShouldContain("is-inactive");
        rows[0].QuerySelector(".toggle-switch input")!.HasAttribute("checked").ShouldBeFalse();
        rows[1].QuerySelector(".toggle-switch input")!.HasAttribute("checked").ShouldBeTrue();
        rows[1].QuerySelector(".amenity-name")!.TextContent.ShouldContain("Wi-Fi");
        rows[1].QuerySelector(".amenity-translations")!.TextContent.ShouldContain("2 / 6");
        rows[1].QuerySelector(".amenity-room-types")!.TextContent.ShouldContain("Deluxe Room, Standard Room");
    }

    [Fact]
    public void KeepTheErrorOnThePageWhenTheLoadFails()
    {
        _amenityService.IndexAnswer = Result.Error("down");
        var cut = Render<Amenities>();

        cut.Find(".inline-alert.is-error").TextContent.ShouldContain("could not be loaded");
        cut.FindAll(".amenity-muted").ShouldBeEmpty();
    }

    [Fact]
    public void CreateAnAmenityWithItsNamesAndIcon()
    {
        var cut = Render<Amenities>();
        cut.FindAll("button").First(b => b.TextContent.Contains("New amenity")).Click();

        cut.Find("#amenity-name-en").Input("Hairdryer");
        cut.Find("#amenity-name-de").Input("Haartrockner");
        cut.Find("#amenity-icon").Change("fa-wind");
        cut.Find("form").Submit();

        _amenityService.LastCreate.ShouldNotBeNull();
        _amenityService.LastCreate.Names["en"].ShouldBe("Hairdryer");
        _amenityService.LastCreate.Names["de"].ShouldBe("Haartrockner");
        _amenityService.LastCreate.Icon.ShouldBe("fa-wind");
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("Hairdryer");
    }

    [Fact]
    public void RequireTheEnglishName()
    {
        var cut = Render<Amenities>();
        cut.FindAll("button").First(b => b.TextContent.Contains("New amenity")).Click();

        cut.Find("#amenity-icon").Change("fa-wind");
        cut.Find("form").Submit();

        _amenityService.LastCreate.ShouldBeNull();
        cut.Markup.ShouldContain("A name in English is required.");
    }

    [Fact]
    public void ShowTheMessageOfARefusedDuplicateName()
    {
        _amenityService.EditAnswer = Result.Conflict("An amenity named 'Wifi' already exists in Dutch.");
        var cut = Render<Amenities>();
        EditWifi(cut);

        cut.Find("form").Submit();

        cut.Find(".amenity-panel .inline-alert-message").TextContent.ShouldBe("An amenity named 'Wifi' already exists in Dutch.");
    }

    [Fact]
    public void DeactivateAnActiveAmenity()
    {
        var cut = Render<Amenities>();

        cut.FindAll(".amenity-table tbody tr")[1].QuerySelector(".toggle-switch input")!.Change(false);

        _amenityService.StatusChanges.ShouldBe([(2, false)]);
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("hidden from guests");
    }

    [Fact]
    public void ActivateAnInactiveAmenity()
    {
        var cut = Render<Amenities>();

        cut.FindAll(".amenity-table tbody tr")[0].QuerySelector(".toggle-switch input")!.Change(true);

        _amenityService.StatusChanges.ShouldBe([(1, true)]);
    }

    [Fact]
    public void ShowTheSwitchAsActiveAgainWhenTheServerRefuses()
    {
        _amenityService.StatusAnswer = Result.NotFound("The amenity does not exist.");
        var cut = Render<Amenities>();

        cut.FindAll(".amenity-table tbody tr")[1].QuerySelector(".toggle-switch input")!.Change(false);

        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Error);
        toast.Message.ShouldContain("does not exist");
        cut.FindAll(".amenity-table tbody tr")[1].QuerySelector(".toggle-switch input")!.HasAttribute("checked").ShouldBeTrue();
    }

    [Fact]
    public void AskBeforeCancellingUnsavedChanges()
    {
        var cut = Render<Amenities>();
        EditWifi(cut);
        cut.Find("#amenity-name-en").Input("Free Wi-Fi");

        cut.Find(".amenity-cancel").Click();
        cut.Find(".unsaved-discard").Click();

        cut.FindAll(".amenity-panel").ShouldBeEmpty();
    }

    [Fact]
    public void KeepTheFormWhenTheAdminKeepsEditing()
    {
        var cut = Render<Amenities>();
        EditWifi(cut);
        cut.Find("#amenity-name-en").Input("Free Wi-Fi");
        cut.Find(".amenity-cancel").Click();

        cut.Find(".unsaved-keep").Click();

        cut.FindAll(".unsaved-dialog").ShouldBeEmpty();
        cut.Find("#amenity-name-en").GetAttribute("value").ShouldBe("Free Wi-Fi");
    }

    [Fact]
    public void CloseAnUnchangedFormWithoutAsking()
    {
        var cut = Render<Amenities>();
        EditWifi(cut);

        cut.Find(".amenity-cancel").Click();

        cut.FindAll(".unsaved-dialog").ShouldBeEmpty();
        cut.FindAll(".amenity-panel").ShouldBeEmpty();
    }

    // clicks the button with the text in the actions cell of the row
    private static void ClickAction(IRenderedComponent<Amenities> cut, int row, string text)
        => cut.FindAll("tbody tr")[row].QuerySelectorAll(".admin-cell-actions button").First(b => b.TextContent.Trim() == text).Click();

    [Fact]
    public void DeleteAnAmenityAfterTheConfirmation()
    {
        var cut = Render<Amenities>();

        ClickAction(cut, 0, "Delete");
        _amenityService.Deleted.ShouldBeEmpty();
        ClickAction(cut, 0, "Confirm delete");

        _amenityService.Deleted.ShouldBe([1]);
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Success);
        toast.Message.ShouldBe("Amenity 'Bathtub' deleted.");
    }

    [Fact]
    public void KeepTheAmenityWhenTheDeleteIsCancelled()
    {
        var cut = Render<Amenities>();

        ClickAction(cut, 0, "Delete");
        ClickAction(cut, 0, "Cancel");

        _amenityService.Deleted.ShouldBeEmpty();
        cut.FindAll("tbody tr")[0].QuerySelectorAll(".admin-cell-actions button").Select(b => b.TextContent.Trim()).ShouldBe(["Edit", "Delete"]);
    }

    [Fact]
    public void ShowTheMessageWhenARoomTypeStillOffersTheAmenity()
    {
        // a room type ticked it after the page loaded, the server refuses
        _amenityService.DeleteAnswer = Result.Conflict("'Bathtub' is still offered by a room type and cannot be deleted.");
        var cut = Render<Amenities>();

        ClickAction(cut, 0, "Delete");
        ClickAction(cut, 0, "Confirm delete");

        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Error);
        toast.Message.ShouldBe("'Bathtub' is still offered by a room type and cannot be deleted.");
    }

    [Fact]
    public void DisableDeleteForAnAmenityARoomTypeOffers()
    {
        var cut = Render<Amenities>();

        var delete = cut.FindAll("tbody tr")[1].QuerySelectorAll(".admin-cell-actions button").First(b => b.TextContent.Trim() == "Delete");

        delete.HasAttribute("disabled").ShouldBeTrue();
        delete.GetAttribute("title").ShouldBe("Offered by a room type, untick it there first");
    }

    [Fact]
    public void StopALinkOfTheAppWhileTheFormHasChanges()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        var cut = Render<Amenities>();
        EditWifi(cut);
        cut.Find("#amenity-name-en").Input("Free Wi-Fi");

        cut.InvokeAsync(() => navigation.NavigateTo("/admin/room-types"));

        cut.WaitForElement(".unsaved-dialog");
        navigation.Uri.ShouldNotEndWith("/admin/room-types");
    }
}
