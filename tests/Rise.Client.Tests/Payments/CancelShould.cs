using Ardalis.Result;
using Microsoft.AspNetCore.Components;
using Rise.Client.Bookings;
using Rise.Shared.Bookings;
using Shouldly;

namespace Rise.Client.Payments;

/// <summary>
/// Tests for the page Stripe sends the guest to after failing or cancelling payment, see Payments/Cancel.razor
/// </summary>
public class CancelShould : BunitContext
{
    private readonly FakeBookingService _bookingService = new();
    private readonly BookingDraft _draft = new();

    public CancelShould()
    {
        Services.AddSingleton<IBookingService>(_bookingService);
        Services.AddSingleton(_draft);
    }

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public void DisplayFailureHeaderAndNextSteps()
    {
        // act
        var cut = Render<Cancel>();

        // assert
        cut.Find("h1").TextContent.ShouldBe("Payment Unsuccessful");
        cut.Find(".cancel-message").TextContent.ShouldContain("not confirmed");
        cut.Find(".next-steps-title").TextContent.ShouldBe("Next Steps");
        var steps = cut.FindAll(".next-step-text");
        steps.Count.ShouldBe(3);
        steps[0].TextContent.ShouldContain("sufficient funds");
        steps[1].TextContent.ShouldContain("retry paying");
        steps[2].TextContent.ShouldContain("contact your bank");
        cut.Find("a.btn-home").TextContent.Trim().ShouldBe("Back to home");
    }

    [Fact]
    public void ShowRetryButtonWhenBookingLoadedFromSessionId()
    {
        // arrange
        var bookingDetail = new BookingDto.Detail
        {
            Id = 42,
            BookingNumber = "20261111-SVM-000042",
            LinkSignature = "0123456789abcdef0123456789abcdef",
            CheckIn = new DateOnly(2026, 12, 1),
            CheckOut = new DateOnly(2026, 12, 5),
            Guest = new BookingDto.GuestDto { Id = 1, Name = "Alice Smith", Email = "alice@example.com", Phone = "+123456789" },
            Rooms = [],
            Payments = [new BookingDto.PaymentDto { Id = 10, Amount = 200m, PaidAt = null }]
        };
        _bookingService.DetailAnswers.Enqueue(Result.Success(bookingDetail));

        Navigation.NavigateTo("/payment/cancel?session_id=cs_test_failed");

        // act
        var cut = Render<Cancel>();

        // assert
        cut.Find(".booking-ref-number").TextContent.ShouldBe("20261111-SVM-000042");
        var retryBtn = cut.Find("button.btn-retry");
        retryBtn.TextContent.Trim().ShouldContain("Retry Payment");
    }

    [Fact]
    public void RetryPaymentNavigatesToNewCheckoutUrl()
    {
        // arrange
        var bookingDetail = new BookingDto.Detail
        {
            Id = 42,
            BookingNumber = "20261111-SVM-000042",
            LinkSignature = "0123456789abcdef0123456789abcdef",
            CheckIn = new DateOnly(2026, 12, 1),
            CheckOut = new DateOnly(2026, 12, 5),
            Guest = new BookingDto.GuestDto { Id = 1, Name = "Alice Smith", Email = "alice@example.com", Phone = "+123456789" },
            Rooms = [],
            Payments = [new BookingDto.PaymentDto { Id = 10, Amount = 200m, PaidAt = null }]
        };
        _bookingService.DetailAnswers.Enqueue(Result.Success(bookingDetail));
        _bookingService.CheckoutAnswer = Result.Success(new BookingResponse.CheckoutSession
        {
            CheckoutUrl = "https://checkout.stripe.com/pay/cs_retry_999",
            SessionId = "cs_retry_999"
        });

        Navigation.NavigateTo("/payment/cancel?session_id=cs_test_failed");
        var cut = Render<Cancel>();

        // act
        cut.Find("button.btn-retry").Click();

        // assert
        _bookingService.CheckoutRequests.ShouldHaveSingleItem().BookingId.ShouldBe(42);
        Navigation.Uri.ShouldBe("https://checkout.stripe.com/pay/cs_retry_999");
    }
}
