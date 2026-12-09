using Ardalis.Result;
using Microsoft.AspNetCore.Components;
using NSubstitute;
using Rise.Client.Common;
using Rise.Shared.Bookings;
using Rise.Shared.Guests;
using Rise.Client.Guests;
using Rise.Shared.Identity;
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
    private readonly ToastService _toasts = new();

    public OverviewShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IBookingService>(_bookingService);
        Services.AddSingleton<IPromotionCodeService>(_promotionCodeService);
        Services.AddSingleton(_toasts);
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
            .ShouldBe($"/search/results?checkIn={TestDrafts.CheckIn:yyyy-MM-dd}&checkOut={TestDrafts.CheckOut:yyyy-MM-dd}&adults={TestDrafts.Adults}&rooms=1");
    }

    [Fact]
    public void KeepTheNumberOfRoomsInTheRoomsEditLink()
    {
        // arrange, a group of 3 in 2 double rooms
        var draft = new BookingDraft();
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, 3, [TestDrafts.DoubleRoom, TestDrafts.DoubleRoom with { RoomId = 2 }]);
        draft.SetGuest(TestDrafts.Guest);

        // act
        var cut = RenderWith(draft);

        // assert, back on the results the search still asks for 2 rooms
        cut.Find(".overview-rooms .overview-edit").GetAttribute("href").ShouldEndWith("&adults=3&rooms=2");
    }

    [Fact]
    public void HideThePayOnSiteSwitchForAGuestThatIsNotAllowed()
    {
        Services.AddSingleton<IGuestService>(new FakeGuestService { IsOnSiteEligible = false });

        var cut = RenderWith(TestDrafts.WithRooms(withGuest: true));

        cut.FindAll(".overview-pay-on-site").ShouldBeEmpty();
    }

    [Fact]
    public void BookWithoutStripeWhenAnAllowedGuestPaysOnSite()
    {
        // arrange
        Services.AddSingleton<IGuestService>(new FakeGuestService { IsOnSiteEligible = true });
        _bookingService.CreateAnswer = Result.Created(new BookingResponse.Create
        {
            BookingId = 1,
            BookingNumber = "20261012-SVM-000042",
            AccessToken = "0123456789abcdef0123456789abcdef",
        });
        var cut = RenderWith(TestDrafts.WithRooms(withGuest: true));

        // act
        cut.Find(".overview-pay-on-site input").Change(true);
        cut.Find(".pay-btn").Click();

        // assert, saved with pay on site, no Stripe checkout, the normal confirmation page with the email out of the url
        _bookingService.CreateRequests.Single().PaymentOption.ShouldBe(BookingPaymentOptions.PayOnSite);
        _bookingService.CheckoutRequests.ShouldBeEmpty();
        Navigation.Uri.ShouldEndWith("/booking/confirmation?booking=0123456789abcdef0123456789abcdef");
        Navigation.HistoryEntryState.ShouldBe("marie@example.com");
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
        // ! the payment starts with the link token and the email of the saved booking, never with its id
        _bookingService.CheckoutRequests.Single().Token.ShouldBe(FakeBookingService.CreatedAccessToken);
        _bookingService.CheckoutRequests.Single().Email.ShouldBe("marie@example.com");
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
        _bookingService.CheckoutRequests.ShouldAllBe(r => r.Token == FakeBookingService.CreatedAccessToken);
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
    public void ShowAToastWhenTooManyBookingsWereMade()
    {
        // arrange, the server limits the bookings per IP address
        _bookingService.CreateAnswer = Result.Unavailable("You made several bookings in a short time.");
        var draft = TestDrafts.WithRooms(withGuest: true);
        var cut = RenderWith(draft);

        // act
        cut.Find(".pay-btn").Click();

        // assert, the guest stays on the page and keeps the draft
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Error);
        toast.Message.ShouldBe("You made several bookings in a short time.");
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
    public void HidePriceOverrideControlsForNonAdminUsers()
    {
        var cut = RenderWith(TestDrafts.WithRooms(withGuest: true));

        cut.FindAll(".overview-override-open").ShouldBeEmpty();
    }

    [Fact]
    public void AllowAdminToOverrideCalculatedNetPriceAndRecalculateVatLive()
    {
        // arrange: admin user, 3 nights with 20% VAT (109 net -> 130.80 incl. VAT -> 392.40 total)
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator);
        var draft = TestDrafts.WithRooms(withGuest: true, withVat: true);
        var cut = RenderWith(draft);

        // act: override net price to 100 / night (100 * 1.20 = 120 / night * 3 nights = 360.00)
        cut.Find(".overview-override-open").Click();
        cut.Find("#override-net-price-1").Change("100");
        cut.Find(".overview-override-apply").Click();

        // assert: updated prices shown live and sent to server on submit
        cut.Find(".overview-room-original-price").TextContent.ShouldBe("€392.40");
        cut.Find(".overview-room-price").TextContent.ShouldBe("€360.00");
        cut.Find(".overview-override-badge").TextContent.ShouldContain("€100.00");
        cut.Find(".overview-total-amount").TextContent.ShouldBe("€360.00");

        cut.Find(".pay-btn").Click();
        _bookingService.CreateRequests.Single().Rooms.Single().CustomNetPricePerNight.ShouldBe(100m);
    }

    [Fact]
    public void RejectNonPositiveNetPriceOverrideInOverview()
    {
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator);
        var draft = TestDrafts.WithRooms(withGuest: true);
        var cut = RenderWith(draft);

        cut.Find(".overview-override-open").Click();
        cut.Find("#override-net-price-1").Change("0");
        cut.Find(".overview-override-apply").Click();

        cut.Find(".overview-override-error").TextContent.ShouldBe("The custom net price must be greater than zero.");
        draft.HasPriceOverrides.ShouldBeFalse();
    }

    [Fact]
    public void ResetOverriddenPriceBackToCalculatedPrice()
    {
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator);
        var draft = TestDrafts.WithRooms(withGuest: true);
        draft.SetNetPriceOverride(1, 80m);
        var cut = RenderWith(draft);

        cut.Find(".overview-total-amount").TextContent.ShouldBe("€240.00");

        cut.Find(".overview-override-reset").Click();

        draft.HasPriceOverrides.ShouldBeFalse();
        cut.Find(".overview-total-amount").TextContent.ShouldBe("€327.00");
        cut.FindAll(".overview-override-badge").ShouldBeEmpty();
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
    public void CreateManualBookingWithOverriddenPriceAndPayOnSite()
    {
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator);
        var draft = new BookingDraft();
        draft.StartManualBooking("Phone");
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);
        draft.SetGuest(TestDrafts.Guest);
        draft.SetPaymentOption(BookingPaymentOptions.PayOnSite);
        var cut = RenderWith(draft);

        cut.Find(".overview-override-open").Click();
        cut.Find("#override-net-price-1").Change("90");
        cut.Find(".overview-override-apply").Click();
        cut.Find(".pay-btn").Click();

        var request = _bookingService.CreateRequests.ShouldHaveSingleItem();
        request.Source.ShouldBe("Phone");
        request.PaymentOption.ShouldBe(BookingPaymentOptions.PayOnSite);
        request.Rooms.Single().CustomNetPricePerNight.ShouldBe(90m);
        _bookingService.CheckoutRequests.ShouldBeEmpty();
        draft.HasPriceOverrides.ShouldBeFalse();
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

    [Fact]
    public void AllowDecimalNetPriceOverrideWithMinAndStepOfOneCent()
    {
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator);
        var draft = TestDrafts.WithRooms(withGuest: true);
        var cut = RenderWith(draft);

        cut.Find(".overview-override-open").Click();
        var input = cut.Find("#override-net-price-1");
        input.GetAttribute("min").ShouldBe("0.01");
        input.GetAttribute("step").ShouldBe("0.01");

        input.Change("99.50");
        cut.Find(".overview-override-apply").Click();

        draft.GetNetPriceOverride(1).ShouldBe(99.50m);
        cut.Find(".overview-override-badge").TextContent.ShouldContain("€99.50");
        cut.Find(".overview-total-amount").TextContent.ShouldBe("€298.50");
    }

    [Fact]
    public void RejectNetPriceOverrideWithMoreThanTwoDecimalPlacesInOverview()
    {
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator);
        var draft = TestDrafts.WithRooms(withGuest: true);
        var cut = RenderWith(draft);

        cut.Find(".overview-override-open").Click();
        cut.Find("#override-net-price-1").Change("99.555");
        cut.Find(".overview-override-apply").Click();

        cut.Find(".overview-override-error").TextContent.ShouldBe("The custom net price can have at most 2 decimal places.");
        draft.HasPriceOverrides.ShouldBeFalse();
    }

    [Fact]
    public async Task RecalculatePromotionDiscountWhenAdminAppliesAndResetsPriceOverride()
    {
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator);
        _promotionCodeService.ValidateAsync(Arg.Any<PromotionCodeRequest.Validate>())
            .Returns(call =>
            {
                var req = call.Arg<PromotionCodeRequest.Validate>();
                var perNight = req.Rooms.Single().CustomNetPricePerNight ?? 109m;
                return Result.Success(new PromotionCodeResponse.Validate
                {
                    Code = req.Code,
                    DiscountAmount = decimal.Round(perNight * 3m * 0.10m, 2, MidpointRounding.AwayFromZero),
                });
            });

        var draft = TestDrafts.WithRooms(withGuest: true);
        var cut = RenderWith(draft);

        cut.Find("#promo-code-input").Input("SAVE10");
        await cut.Find(".overview-promo-apply-btn").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        draft.PromotionDiscount.ShouldBe(32.70m);

        // Apply price override -> promo validation receives CustomNetPricePerNight and recalculates discount
        cut.Find(".overview-override-open").Click();
        cut.Find("#override-net-price-1").Change("100");
        await cut.Find(".overview-override-apply").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        draft.PromotionDiscount.ShouldBe(30.00m);
        cut.Find(".overview-total-amount").TextContent.ShouldBe("€270.00");

        // Reset price override -> promo validation recalculates back to calculated price discount
        await cut.Find(".overview-override-reset").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        draft.HasPriceOverrides.ShouldBeFalse();
        draft.PromotionDiscount.ShouldBe(32.70m);
        cut.Find(".overview-total-amount").TextContent.ShouldBe("€294.30");
    }

    [Fact]
    public async Task RemovePromotionDiscountWhenRevalidationFailsAfterPriceOverride()
    {
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator);
        var callCount = 0;
        _promotionCodeService.ValidateAsync(Arg.Any<PromotionCodeRequest.Validate>())
            .Returns(_ => ++callCount == 1
                ? Result.Success(new PromotionCodeResponse.Validate { Code = "SAVE10", DiscountAmount = 32.70m })
                : Result.Invalid(new ValidationError("Promotion code is no longer valid.")));

        var draft = TestDrafts.WithRooms(withGuest: true);
        var cut = RenderWith(draft);

        cut.Find("#promo-code-input").Input("SAVE10");
        await cut.Find(".overview-promo-apply-btn").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        draft.PromotionDiscount.ShouldBe(32.70m);

        cut.Find(".overview-override-open").Click();
        cut.Find("#override-net-price-1").Change("90");
        await cut.Find(".overview-override-apply").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        draft.HasPromotion.ShouldBeFalse();
        draft.PromotionDiscount.ShouldBe(0m);
        cut.Find(".overview-promo-error").TextContent.ShouldContain("no longer valid");
        cut.Find(".overview-total-amount").TextContent.ShouldBe("€270.00");
    }

    /// <summary>
    /// the guest can go back to the details form, the step before the overview
    /// </summary>
    [Fact]
    public void LinkBackToTheGuestDetails()
    {
        // act
        var cut = RenderWith(TestDrafts.WithRooms(withGuest: true));

        // assert
        var back = cut.Find(".overview-back-btn");
        back.TextContent.Trim().ShouldBe("Back to your details");
        back.GetAttribute("href").ShouldBe("/guests/create");
    }

    /// <summary>
    /// a simulation has no guest details step, so going back means the extras
    /// </summary>
    [Fact]
    public void LinkBackToTheExtrasInASimulation()
    {
        // arrange
        var draft = new BookingDraft();
        draft.StartSimulation();
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);

        // act
        var cut = RenderWith(draft);

        // assert
        var back = cut.Find(".overview-back-btn");
        back.TextContent.Trim().ShouldBe("Back to extras");
        back.GetAttribute("href").ShouldBe("/booking/extras");
    }
}
