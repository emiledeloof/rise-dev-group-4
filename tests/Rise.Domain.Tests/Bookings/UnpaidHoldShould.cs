using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;

namespace Rise.Domain.Tests.Bookings;

/// <summary>
/// the 30 minutes an unpaid website booking holds its rooms, <see cref="Booking.UnpaidHoldExpired"/> and <see cref="Booking.ReleaseUnpaidHold"/>
/// </summary>
public class UnpaidHoldShould
{
    private static readonly DateTime CreatedAt = new(2026, 10, 1, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime AfterHold = CreatedAt.AddMinutes(31);

    private static Booking CreateBooking(
        string? source = null,
        BookingPaymentOption paymentOption = BookingPaymentOption.Stripe)
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 2));
        var rate = room.RoomType.AddRate("Standard", 100m);
        var booking = new Booking("20261001-SVM-000001",
            new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium")),
            new DateOnly(2026, 10, 10),
            new DateOnly(2026, 10, 12),
            2,
            source: source,
            paymentOption: paymentOption)
        {
            CreatedAt = CreatedAt,
        };
        booking.AddRoom(room, rate);
        return booking;
    }

    [Fact]
    public void GiveTheRoomsBackAfter30MinutesWithoutPayment()
    {
        var booking = CreateBooking();
        booking.AddPayment(200m, "cs_test_1", "https://checkout.stripe.com/c/pay/cs_test_1");

        booking.ReleaseUnpaidHold(AfterHold);

        booking.IsCancelled.ShouldBeTrue();
        booking.Rooms.ShouldHaveSingleItem().RefundAmount.ShouldBe(0m);
    }

    [Fact]
    public void HoldTheRoomsDuringThe30Minutes()
    {
        CreateBooking().UnpaidHoldExpired(CreatedAt.AddMinutes(29)).ShouldBeFalse();
    }

    [Fact]
    public void KeepTheRoomsOncePaid()
    {
        var booking = CreateBooking();
        booking.AddPayment(200m, "cs_test_1").MarkAsPaid(CreatedAt.AddMinutes(5));

        booking.UnpaidHoldExpired(AfterHold).ShouldBeFalse();
    }

    [Theory]
    [InlineData(BookingPaymentOption.PayOnSite)]
    [InlineData(BookingPaymentOption.NoPaymentYet)]
    public void KeepTheRoomsOfABookingThatPaysLater(BookingPaymentOption paymentOption)
    {
        CreateBooking(paymentOption: paymentOption).UnpaidHoldExpired(AfterHold).ShouldBeFalse();
    }

    [Fact]
    public void KeepTheRoomsOfAManualBooking()
    {
        CreateBooking(source: "Phone").UnpaidHoldExpired(AfterHold).ShouldBeFalse();
    }

    [Fact]
    public void LeaveAnEmailedLinkToItsOwnExpiry()
    {
        var booking = CreateBooking();
        booking.AddPayment(200m, "cs_test_1", "https://checkout.stripe.com/c/pay/cs_test_1").MarkLinkSent(AfterHold);

        booking.UnpaidHoldExpired(AfterHold).ShouldBeFalse();
    }

    [Fact]
    public void RefuseToReleaseAHoldThatIsStillValid()
    {
        Should.Throw<InvalidOperationException>(() => CreateBooking().ReleaseUnpaidHold(CreatedAt.AddMinutes(10)));
    }
}
