using Microsoft.Extensions.Configuration;
using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Services.Email;
using Rise.Shared.Email;
using Shouldly;
using Xunit;

namespace Rise.Services.Tests.Email;

/// <summary>
/// a booking for 2 nights with a garden suite and a sea view room, both 100 a night
/// </summary>
public class BookingEmailTestValuesShould
{
    private static readonly DateTime CancelledAt = new(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc);

    private static (Booking Booking, BookingRoom Garden, BookingRoom Sea) CreateBooking()
    {
        var guest = new Guest("Jan <b>Janssens</b>", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium"));
        var booking = new Booking("20261001-SVM-000001", guest, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 12), 2);
        var garden = new Room("101", new RoomType("Garden Suite"));
        var sea = new Room("102", new RoomType("Sea View Room"));
        var a = booking.AddRoom(garden, garden.RoomType.AddRate("Flexible", 100m));
        var b = booking.AddRoom(sea, sea.RoomType.AddRate("Flexible", 100m));
        return (booking, a, b);
    }

    [Fact]
    public void UseSampleRefundValuesWithoutCancellation()
    {
        var (booking, _, _) = CreateBooking();

        var values = new RefundDecisionTestValues().Build(booking);

        values.Subject[RefundDecisionPlaceholders.CancellationReason].ShouldBe("Sample reason (test email)");
        values.Body[RefundDecisionPlaceholders.CancellationScope].ShouldBe("Your booking has been cancelled.");
        values.Body[RefundDecisionPlaceholders.RoomsTable].ShouldContain("Garden Suite");
        values.Body[RefundDecisionPlaceholders.RoomsTable].ShouldContain("Sea View Room");
    }

    [Fact]
    public void UseTheLastCancellationForTheRefundDecision()
    {
        var (booking, garden, _) = CreateBooking();
        booking.CancelRooms([new RoomCancellation(garden, 0m)], CancelledAt, "Change of plans");

        var values = new RefundDecisionTestValues().Build(booking);

        values.Subject[RefundDecisionPlaceholders.CancellationReason].ShouldBe("Change of plans");
        values.Body[RefundDecisionPlaceholders.RoomsTable].ShouldContain("Garden Suite");
        values.Body[RefundDecisionPlaceholders.RoomsTable].ShouldNotContain("Sea View Room");
    }

    [Fact]
    public void ListCancelledAndRemainingRooms()
    {
        var (booking, garden, _) = CreateBooking();
        booking.CancelRooms([new RoomCancellation(garden, 0m)], CancelledAt, "Change of plans");

        var values = new BookingCancellationTestValues().Build(booking);

        values.Body[BookingCancellationPlaceholders.CancelledRooms].ShouldBe("<ul><li>Garden Suite</li></ul>");
        values.Body[BookingCancellationPlaceholders.RemainingRooms].ShouldBe("<ul><li>Sea View Room</li></ul>");
    }

    [Fact]
    public void ShowAllRoomsAsCancelledWithoutCancellation()
    {
        var (booking, _, _) = CreateBooking();

        var values = new BookingCancellationTestValues().Build(booking);

        values.Body[BookingCancellationPlaceholders.CancelledRooms].ShouldBe("<ul><li>Garden Suite</li><li>Sea View Room</li></ul>");
        values.Body[BookingCancellationPlaceholders.RemainingRooms].ShouldBe("<p>None, the whole booking is cancelled.</p>");
    }

    [Fact]
    public void EncodeTheGuestNameInTheCancellationBody()
    {
        var (booking, _, _) = CreateBooking();

        var values = new BookingCancellationTestValues().Build(booking);

        values.Body[BookingCancellationPlaceholders.GuestName].ShouldBe("Jan &lt;b&gt;Janssens&lt;/b&gt;");
        values.Subject[BookingCancellationPlaceholders.GuestName].ShouldBe("Jan <b>Janssens</b>");
    }

    [Fact]
    public void NotSendTheGuestAccessLinkInAConfirmationTest()
    {
        var (booking, _, _) = CreateBooking();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Stripe:SuccessUrl"] = "https://hotel.example.com/booking/success" })
            .Build();

        var values = new BookingConfirmationTestValues(configuration).Build(booking);

        values.Body[BookingConfirmationPlaceholders.BookingLink].ShouldContain("https://hotel.example.com/booking/details/test");
        values.Body.Values.ShouldAllBe(v => !v.Contains(booking.AccessToken));
    }
}
