using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Components;

/// <summary>
/// tests for the <see cref="SelectionSummary"/> of the results page
/// each test follows 3 steps, arrange to prepare, act to do the action, assert to check the result
/// </summary>
public class SelectionSummaryShould : BunitContext
{
    /// <summary>
    /// sets up the xunit logger like the other client tests
    /// </summary>
    public SelectionSummaryShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
    }

    // renders the summary with the given rooms for a 3 nights stay
    private IRenderedComponent<SelectionSummary> RenderSummary(params SelectedRoom[] rooms) =>
        Render<SelectionSummary>(p => p
            .Add(x => x.Rooms, rooms)
            .Add(x => x.Nights, 3));

    /// <summary>
    /// nothing picked shows the hint, no lines and no total
    /// </summary>
    [Fact]
    public void ShowAHintWhenNothingIsPicked()
    {
        // arrange and act
        var cut = RenderSummary();

        // assert
        cut.Find(".selection-summary-empty").TextContent.ShouldBe("Choose a rate on a room to add it here.");
        cut.FindAll(".selection-summary-total").ShouldBeEmpty();
    }

    /// <summary>
    /// one line per picked room with its name, rate and price
    /// </summary>
    [Fact]
    public void ShowOneLinePerPickedRoom()
    {
        // arrange and act
        var cut = RenderSummary(
            new SelectedRoom("Double Room", "Non-refundable", 327m),
            new SelectedRoom("Single Room", "Fully refundable", 297m));

        // assert, 2 lines, the 1st one checked in detail
        var lines = cut.FindAll(".selection-summary-room");
        lines.Count.ShouldBe(2);
        lines[0].QuerySelector(".selection-summary-room-name")!.TextContent.ShouldBe("Double Room");
        lines[0].QuerySelector(".selection-summary-rate-name")!.TextContent.ShouldBe("Non-refundable");
        lines[0].QuerySelector(".selection-summary-price")!.TextContent.ShouldBe("€327.00");
    }

    /// <summary>
    /// the total adds up the price of every picked room
    /// </summary>
    [Fact]
    public void AddUpTheTotalOfAllRooms()
    {
        // arrange and act, 327 + 297 = 624
        var cut = RenderSummary(
            new SelectedRoom("Double Room", "Non-refundable", 327m),
            new SelectedRoom("Single Room", "Fully refundable", 297m));

        // assert
        cut.Find(".selection-summary-total").TextContent.ShouldContain("€624.00");
    }

    /// <summary>
    /// with VAT the paid price is labelled incl. VAT and the excl. VAT amount from the server is shown as info only
    /// </summary>
    [Fact]
    public void ShowTheVatInclusivePriceAndTheVatExclusiveAmountAsInfo()
    {
        // arrange and act, 327 and 297 incl. VAT, 272.50 and 247.50 excl. VAT sent by the server
        var cut = RenderSummary(
            new SelectedRoom("Double Room", "Non-refundable", 327m, 272.50m),
            new SelectedRoom("Single Room", "Fully refundable", 297m, 247.50m));

        // assert
        var lines = cut.FindAll(".selection-summary-room");
        lines.Count.ShouldBe(2);
        lines[0].QuerySelector(".selection-summary-price")!.TextContent.ShouldBe("€327.00");
        lines[0].QuerySelector(".selection-summary-price-label")!.TextContent.ShouldBe("incl. VAT");
        cut.Find(".selection-summary-total-label").TextContent.ShouldBe("Total (incl. VAT)");
        cut.Find(".selection-summary-total-amount").TextContent.ShouldBe("€624.00");
        cut.Markup.ShouldNotContain("VAT amount");
    }

    /// <summary>
    /// without VAT (disabled or 0) there is no excl. VAT amount, no VAT label and no VAT notice
    /// </summary>
    [Fact]
    public void ShowNoVatInfoWhenVatDoesNotApply()
    {
        // arrange and act, the server sends no excl. VAT amount
        var cut = RenderSummary(
            new SelectedRoom("Double Room", "Non-refundable", 327m),
            new SelectedRoom("Single Room", "Fully refundable", 297m));

        // assert
        cut.Find(".selection-summary-price").TextContent.ShouldBe("€327.00");
        cut.FindAll(".selection-summary-price-label").ShouldBeEmpty();
        cut.FindAll(".selection-summary-excl-vat").ShouldBeEmpty();
        cut.Find(".selection-summary-total-label").TextContent.ShouldBe("Total");
        cut.Find(".selection-summary-total-amount").TextContent.ShouldBe("€624.00");
        cut.Markup.ShouldNotContain("VAT");
    }

    /// <summary>
    /// the nb of nights is shown under the title
    /// </summary>
    [Fact]
    public void ShowTheNbOfNights()
    {
        // arrange and act
        var cut = RenderSummary();

        // assert
        cut.Find(".selection-summary-meta").TextContent.ShouldBe("3 nights");
    }

    /// <summary>
    /// the continue button is disabled when no room is selected
    /// </summary>
    [Fact]
    public void DisableContinueButtonWhenNoRoomsSelected()
    {
        // arrange and act
        var cut = RenderSummary();

        // assert
        cut.Find("button").HasAttribute("disabled").ShouldBeTrue();
    }

    /// <summary>
    /// the continue button tells the page, the page stores the selection and moves on
    /// </summary>
    [Fact]
    public void CallOnContinueWhenRoomsSelected()
    {
        // arrange
        var continued = false;
        var cut = Render<SelectionSummary>(p => p
            .Add(x => x.Rooms, [new SelectedRoom("Double Room", "Standard", 150m)])
            .Add(x => x.Nights, 3)
            .Add(x => x.OnContinue, () => continued = true));

        // act
        cut.Find("button").Click();

        // assert
        continued.ShouldBeTrue();
    }

    /// <summary>
    /// 3 adults and 1 double room, the summary says why and the guest can't continue
    /// </summary>
    [Fact]
    public void DisableContinueWhenTheRoomsAreTooSmall()
    {
        // arrange and act
        var cut = Render<SelectionSummary>(p => p
            .Add(x => x.Rooms, [new SelectedRoom("Double Room", "Non-refundable", 327m)])
            .Add(x => x.Nights, 3)
            .Add(x => x.Guests, 3)
            .Add(x => x.Capacity, 2));

        // assert
        cut.Find(".selection-summary-warning").TextContent.ShouldBe("These rooms fit 2 guests, you are 3. Add a room to continue.");
        cut.Find("button").HasAttribute("disabled").ShouldBeTrue();
    }

    /// <summary>
    /// rooms with a bed for everyone, no warning and continue works
    /// </summary>
    [Fact]
    public void EnableContinueWhenTheRoomsFitTheGroup()
    {
        // arrange and act
        var cut = Render<SelectionSummary>(p => p
            .Add(x => x.Rooms, [new SelectedRoom("Double Room", "Non-refundable", 327m), new SelectedRoom("Double Room", "Non-refundable", 327m)])
            .Add(x => x.Nights, 3)
            .Add(x => x.Guests, 3)
            .Add(x => x.Capacity, 4));

        // assert
        cut.FindAll(".selection-summary-warning").ShouldBeEmpty();
        cut.Find("button").HasAttribute("disabled").ShouldBeFalse();
    }
}
