using Ardalis.Result;
using Microsoft.AspNetCore.Components;
using NSubstitute;
using Rise.Shared.Bookings;
using Rise.Shared.PromotionCodes;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Bookings;

/// <summary>
/// tests for the booking overview page, see Bookings/Overview.razor
/// each test follows 3 steps, arrange to prepare, act to do the action, assert to check the result
/// </summary>
public class OverviewShould : BunitContext
{
    private readonly FakeBookingService _bookingService = new();
    private readonly IPromotionCodeService _promotionCodeService = Substitute.For<IPromotionCodeService>();

    public OverviewShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IBookingService>(_bookingService);
        Services.AddSingleton<IPromotionCodeService>(_promotionCodeService);
    }

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    // plugs the draft and opens the overview
    private IRenderedComponent<Overview> RenderWith(BookingDraft draft)
    {
        Services.AddSingleton(draft);
        Navigation.NavigateTo("booking/overview");
        return Render<Overview>();
    }

    [Fact]
    public void GoBackToTheSearchWhenNoRoomIsPicked()
    {
        // arrange and act, eg after a page refresh
        RenderWith(new BookingDraft());

        // assert
        Navigation.Uri.ShouldEndWith("/search");
    }

    [Fact]
    public void GoBackToTheGuestFormWhenTheDetailsAreMissing()
    {
        // arrange and act
        RenderWith(TestDrafts.WithRooms());

        // assert
        Navigation.Uri.ShouldEndWith("/guests/create");
    }

    [Fact]
    public void ShowTheStayTheRoomsAndTheGuest()
    {
        // arrange and act
        var cut = RenderWith(TestDrafts.WithRooms(withGuest: true));

        // assert
        cut.Find(".overview-stay").TextContent.ShouldContain("3 nights");
        cut.Find(".overview-stay").TextContent.ShouldContain("2 guests");
        cut.Find(".overview-room-name").TextContent.ShouldBe("Double Room");
        cut.Find(".overview-rate-name").TextContent.ShouldContain("Non-refundable");
        cut.Find(".overview-rate-description").TextContent.ShouldBe("No refund after booking");
        cut.Find(".overview-rate-policy").TextContent.ShouldBe("Non-refundable, no refund if you cancel");
        cut.Find(".overview-room-price").TextContent.ShouldBe("€327.00");
        cut.Find(".overview-guest").TextContent.ShouldContain("Marie Peeters");
        cut.Find(".overview-guest").TextContent.ShouldContain("marie@example.com");
        cut.Find(".overview-total").TextContent.ShouldContain("€327.00");
    }

    /// <summary>
    /// with VAT the room shows the price paid labelled incl. VAT and the excl. VAT amount as info only
    /// </summary>
    [Fact]
    public void ShowTheVatInclusivePriceAndTheVatExclusiveAmountAsInfo()
    {
        // arrange and act
        var cut = RenderWith(TestDrafts.WithRooms(withGuest: true, withVat: true));

        // assert
        cut.Find(".overview-room-price").TextContent.ShouldBe("€392.40");
        cut.Find(".overview-room-price-label").TextContent.ShouldBe("incl. VAT");
        cut.Find(".overview-total-label").TextContent.ShouldBe("Total (incl. VAT)");
        cut.Find(".overview-total-amount").TextContent.ShouldBe("€392.40");
    }

    /// <summary>
    /// without VAT (disabled or 0) there is no excl. VAT amount, no VAT label and no VAT notice
    /// </summary>
    [Fact]
    public void ShowNoVatInfoWhenVatDoesNotApply()
    {
        // arrange and act
        var cut = RenderWith(TestDrafts.WithRooms(withGuest: true));

        // assert
        cut.Find(".overview-room-price").TextContent.ShouldBe("€327.00");
        cut.FindAll(".overview-room-price-label").ShouldBeEmpty();
        cut.FindAll(".overview-room-excl-vat").ShouldBeEmpty();
        cut.Find(".overview-total-label").TextContent.ShouldBe("Total");
        cut.Find(".overview-total-amount").TextContent.ShouldBe("€327.00");
        cut.Markup.ShouldNotContain("VAT");
    }

    [Fact]
    public void LinkTheRoomsEditBackToTheResultsOfTheSameDates()
    {
        // arrange and act
        var cut = RenderWith(TestDrafts.WithRooms(withGuest: true));

        // assert
        cut.Find(".overview-rooms .overview-edit").GetAttribute("href")
            .ShouldBe($"/search/results?checkIn={TestDrafts.CheckIn:yyyy-MM-dd}&checkOut={TestDrafts.CheckOut:yyyy-MM-dd}&adults={TestDrafts.Adults}");
    }

    [Fact]
    public void SaveTheBookingAndOpenStripeCheckoutOnPayNow()
    {
        // arrange
        var draft = TestDrafts.WithRooms(withGuest: true);
        var cut = RenderWith(draft);

        // act
        cut.Find(".pay-btn").Click();

        // assert, the request holds the picked room and rate, the checkout is for the saved booking, the draft is emptied
        var request = _bookingService.CreateRequests.Single();
        request.CheckIn.ShouldBe(TestDrafts.CheckIn);
        request.Adults.ShouldBe(TestDrafts.Adults);
        request.Rooms.Single().RoomId.ShouldBe(1);
        request.Rooms.Single().RateId.ShouldBe(1);
        request.Guest.Email.ShouldBe("marie@example.com");
        _bookingService.CheckoutRequests.Single().BookingId.ShouldBe(1);
        draft.HasRooms.ShouldBeFalse();
        Navigation.Uri.ShouldBe("https://checkout.stripe.com/c/pay/cs_test_123");
    }

    [Fact]
    public void ShowAnErrorAndKeepTheDraftWhenTheCheckoutFails()
    {
        // arrange
        _bookingService.CheckoutAnswer = Result.Error();
        var draft = TestDrafts.WithRooms(withGuest: true);
        var cut = RenderWith(draft);

        // act
        cut.Find(".pay-btn").Click();

        // assert, the guest stays on the page and can try again
        cut.Find(".overview-error").TextContent.ShouldContain("could not start the payment");
        draft.HasRooms.ShouldBeTrue();
        Navigation.Uri.ShouldEndWith("/booking/overview");
    }

    [Fact]
    public void NotSaveTheBookingTwiceWhenRetryingTheCheckout()
    {
        // arrange, the 1st checkout fails
        _bookingService.CheckoutAnswer = Result.Error();
        var cut = RenderWith(TestDrafts.WithRooms(withGuest: true));
        cut.Find(".pay-btn").Click();

        // act, the 2nd one works
        _bookingService.CheckoutAnswer = Result.Success(new BookingResponse.CheckoutSession
        {
            CheckoutUrl = "https://checkout.stripe.com/c/pay/cs_test_456",
            SessionId = "cs_test_456",
        });
        cut.Find(".pay-btn").Click();

        // assert, the booking is saved once and the checkout is asked twice for it
        _bookingService.CreateRequests.Count.ShouldBe(1);
        _bookingService.CheckoutRequests.Count.ShouldBe(2);
        _bookingService.CheckoutRequests.ShouldAllBe(r => r.BookingId == 1);
        Navigation.Uri.ShouldBe("https://checkout.stripe.com/c/pay/cs_test_456");
    }

    [Fact]
    public void ShowAMessageWhenARoomIsNoLongerAvailable()
    {
        // arrange
        _bookingService.CreateAnswer = Result.Conflict("Double Room is no longer available for these dates.");
        var draft = TestDrafts.WithRooms(withGuest: true);
        var cut = RenderWith(draft);

        // act
        cut.Find(".pay-btn").Click();

        // assert, the guest stays on the page and keeps the draft
        cut.Find(".overview-error").TextContent.ShouldContain("Double Room is no longer available");
        cut.Find(".overview-error a").TextContent.Trim().ShouldBe("Choose other rooms");
        draft.HasRooms.ShouldBeTrue();
        Navigation.Uri.ShouldEndWith("/booking/overview");
    }

    [Fact]
    public void ShowTheErrorsWhenTheBookingIsInvalid()
    {
        // arrange
        _bookingService.CreateAnswer = Result.Invalid(new ValidationError("Check-in can't be in the past."));
        var cut = RenderWith(TestDrafts.WithRooms(withGuest: true));

        // act
        cut.Find(".pay-btn").Click();

        // assert
        cut.Find(".overview-error").TextContent.ShouldContain("Check-in can't be in the past.");
    }

    [Fact]
    public void ShowPriceSimulationWithoutGuestDetailsAndWithoutPayButton()
    {
        // arrange
        var draft = new BookingDraft();
        draft.StartSimulation();
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoomWithVat]);
        draft.SetExtras([new DraftExtra(1, "Breakfast × 2 nights", 2, 60m)]);

        // act
        var cut = RenderWith(draft);

        // assert
        Navigation.Uri.ShouldEndWith("/booking/overview");
        cut.Find(".simulation-banner").TextContent.ShouldContain("Simulation mode");
        cut.FindAll(".overview-guest").ShouldBeEmpty();
        cut.FindAll(".pay-btn").ShouldBeEmpty();
        cut.Find(".overview-quote-breakdown").TextContent.ShouldContain("€392.40");
        cut.Find(".overview-quote-breakdown").TextContent.ShouldContain("€60.00");
        cut.Find(".overview-quote-breakdown").TextContent.ShouldContain("€327.00");
        cut.Find(".overview-quote-breakdown").TextContent.ShouldContain("€65.40");
        cut.Find(".overview-total-amount").TextContent.ShouldBe("€452.40");
        _bookingService.CreateRequests.ShouldBeEmpty();
        Should.Throw<InvalidOperationException>(() => draft.ToCreateRequest());
    }

    [Fact]
    public void ResetDraftAndKeepSimulationModeWhenStartingNewSimulation()
    {
        // arrange
        var draft = new BookingDraft();
        draft.StartSimulation();
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);
        var cut = RenderWith(draft);

        // act
        cut.Find(".simulation-new-btn").Click();

        // assert
        draft.IsSimulation.ShouldBeTrue();
        draft.HasRooms.ShouldBeFalse();
        _bookingService.CreateRequests.ShouldBeEmpty();
        Navigation.Uri.ShouldEndWith("/search");
    }

    [Fact]
    public void ClearDraftAndNavigateToBookingListWhenEndingSimulation()
    {
        // arrange
        var draft = new BookingDraft();
        draft.StartSimulation();
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);
        var cut = RenderWith(draft);

        // act
        cut.Find(".simulation-end-btn").Click();

        // assert
        draft.IsSimulation.ShouldBeFalse();
        draft.HasRooms.ShouldBeFalse();
        _bookingService.CreateRequests.ShouldBeEmpty();
        Navigation.Uri.ShouldEndWith("/admin/booking-list");
    }

    [Fact]
    public void ShowSourceAndPaymentOptionsForManualBooking()
    {
        var draft = new BookingDraft();
        draft.StartManualBooking("Phone");
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);
        draft.SetGuest(TestDrafts.Guest);

        var cut = RenderWith(draft);

        cut.Find(".overview-manual-source").TextContent.ShouldContain("Phone");
        cut.FindAll(".overview-payment-option").Count.ShouldBe(3);
    }

    [Fact]
    public void CreateManualBookingWithPayOnSiteWithoutStartingStripeCheckout()
    {
        var draft = new BookingDraft();
        draft.StartManualBooking("Phone");
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);
        draft.SetGuest(TestDrafts.Guest);
        draft.SetPaymentOption(BookingPaymentOptions.PayOnSite);
        var cut = RenderWith(draft);

        cut.Find(".pay-btn").Click();

        var request = _bookingService.CreateRequests.ShouldHaveSingleItem();
        request.Source.ShouldBe("Phone");
        request.PaymentOption.ShouldBe(BookingPaymentOptions.PayOnSite);
        _bookingService.CheckoutRequests.ShouldBeEmpty();
        draft.IsManualBooking.ShouldBeFalse();
        Navigation.Uri.ShouldEndWith("/admin/bookings/1");
    }

    [Fact]
    public void CreateManualBookingWithNoPaymentYetWithoutStartingStripeCheckout()
    {
        var draft = new BookingDraft();
        draft.StartManualBooking("E-mail");
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);
        draft.SetGuest(TestDrafts.Guest);
        draft.SetPaymentOption(BookingPaymentOptions.NoPaymentYet);
        var cut = RenderWith(draft);

        cut.Find(".pay-btn").Click();

        var request = _bookingService.CreateRequests.ShouldHaveSingleItem();
        request.Source.ShouldBe("E-mail");
        request.PaymentOption.ShouldBe(BookingPaymentOptions.NoPaymentYet);
        _bookingService.CheckoutRequests.ShouldBeEmpty();
        draft.IsManualBooking.ShouldBeFalse();
        Navigation.Uri.ShouldEndWith("/admin/bookings/1");
    }

    [Fact]
    public async Task ApplyPromotionCodeAndDisplayDiscountLine()
    {
        // arrange
        _promotionCodeService.ValidateAsync(Arg.Any<PromotionCodeRequest.Validate>())
            .Returns(Result.Success(new PromotionCodeResponse.Validate
            {
                Code = "SAVE20",
                DiscountAmount = 65.40m,
            }));

        var cut = RenderWith(TestDrafts.WithRooms(withGuest: true));

        // act
        var input = cut.Find("#promo-code-input");
        input.Input("SAVE20");
        await cut.Find(".overview-promo-apply-btn").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        // assert
        cut.Find(".overview-promo-tag").TextContent.ShouldContain("SAVE20");
        cut.Find(".overview-discount-row").TextContent.ShouldContain("Discount (SAVE20)");
        cut.Find(".overview-discount-amount").TextContent.ShouldContain("65.40");
        cut.Find(".overview-total-amount").TextContent.ShouldBe("€261.60");
    }

    [Fact]
    public async Task ShowErrorMessageWhenPromotionCodeIsInvalid()
    {
        // arrange
        _promotionCodeService.ValidateAsync(Arg.Any<PromotionCodeRequest.Validate>())
            .Returns(Result.Invalid(new ValidationError("Code", "Promotion code 'INVALID' is not active.")));

        var cut = RenderWith(TestDrafts.WithRooms(withGuest: true));

        // act
        var input = cut.Find("#promo-code-input");
        input.Input("INVALID");
        await cut.Find(".overview-promo-apply-btn").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        // assert
        cut.Find(".overview-promo-error").TextContent.ShouldContain("not active");
        cut.FindAll(".overview-promo-tag").ShouldBeEmpty();
    }

    [Fact]
    public async Task RemoveAppliedPromotionCodeAndRestoreBasePrice()
    {
        // arrange
        _promotionCodeService.ValidateAsync(Arg.Any<PromotionCodeRequest.Validate>())
            .Returns(Result.Success(new PromotionCodeResponse.Validate
            {
                Code = "SAVE20",
                DiscountAmount = 65.40m,
            }));

        var cut = RenderWith(TestDrafts.WithRooms(withGuest: true));
        var input = cut.Find("#promo-code-input");
        input.Input("SAVE20");
        await cut.Find(".overview-promo-apply-btn").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.Find(".overview-total-amount").TextContent.ShouldBe("€261.60");

        // act
        cut.Find(".overview-promo-remove").Click();

        // assert
        cut.FindAll(".overview-promo-tag").ShouldBeEmpty();
        cut.FindAll(".overview-discount-row").ShouldBeEmpty();
        cut.Find(".overview-total-amount").TextContent.ShouldBe("€327.00");
    }
}
