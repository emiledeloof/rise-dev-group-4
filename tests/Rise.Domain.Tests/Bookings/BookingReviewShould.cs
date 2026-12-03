using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;

namespace Rise.Domain.Tests.Bookings;

/// <summary>
/// when the guest may review a stay, see <see cref="Booking.CanBeReviewed"/>
/// </summary>
public class BookingReviewShould
{
    private static readonly DateOnly CheckIn = new(2026, 10, 10);
    private static readonly DateOnly CheckOut = new(2026, 10, 12);
    private static readonly DateTime PaidAt = new(2026, 10, 1, 10, 0, 0, DateTimeKind.Utc);

    // 2 nights at 100, 200 to pay
    private static (Booking Booking, BookingRoom Room) CreateBooking()
    {
        var booking = new Booking("20261006-0042",
            new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium")),
            CheckIn, CheckOut, 2);
        var room = new Room("101", new RoomType("Standard Room"));
        var bookingRoom = booking.AddRoom(room, room.RoomType.AddRate("Standard", 100m));
        return (booking, bookingRoom);
    }

    private static Booking PaidBooking()
    {
        var (booking, _) = CreateBooking();
        booking.AddPayment(200m).MarkAsPaid(PaidAt);
        return booking;
    }

    [Fact]
    public void BeReviewableFromTheCheckOutDay()
    {
        var booking = PaidBooking();

        booking.CanBeReviewed(CheckOut).ShouldBeTrue();
        booking.CanBeReviewed(CheckOut.AddDays(30)).ShouldBeTrue();
    }

    [Fact]
    public void NotBeReviewableBeforeTheCheckOutDay()
    {
        var booking = PaidBooking();

        booking.CanBeReviewed(CheckIn).ShouldBeFalse();
        booking.CanBeReviewed(CheckOut.AddDays(-1)).ShouldBeFalse();
    }

    [Fact]
    public void NotBeReviewableWhenNothingWasPaid()
    {
        var (booking, _) = CreateBooking();

        booking.IsFullyPaid.ShouldBeFalse();
        booking.CanBeReviewed(CheckOut).ShouldBeFalse();
    }

    [Fact]
    public void NotBeReviewableWhenOnlyADepositWasPaid()
    {
        var (booking, _) = CreateBooking();
        booking.AddPayment(50m).MarkAsPaid(PaidAt);

        booking.IsFullyPaid.ShouldBeFalse();
        booking.CanBeReviewed(CheckOut).ShouldBeFalse();
    }

    [Fact]
    public void NotBeReviewableWhileThePaymentIsOpen()
    {
        var (booking, _) = CreateBooking();
        // a stripe checkout that was started but never paid
        booking.AddPayment(200m);

        booking.CanBeReviewed(CheckOut).ShouldBeFalse();
    }

    [Fact]
    public void NotBeReviewableWhenABillLineIsStillOpen()
    {
        var booking = PaidBooking();
        booking.AddBillLine("Minibar", 1, 20m, 0m);

        booking.IsFullyPaid.ShouldBeFalse();
        booking.CanBeReviewed(CheckOut).ShouldBeFalse();
    }

    [Fact]
    public void BeReviewableWhenPaidOnSite()
    {
        var (booking, _) = CreateBooking();
        booking.RecordPayment(200m, PaymentMethod.Cash, PaidAt);

        booking.CanBeReviewed(CheckOut).ShouldBeTrue();
    }

    [Fact]
    public void NotBeReviewableWhenCancelled()
    {
        var (booking, room) = CreateBooking();
        booking.AddPayment(200m).MarkAsPaid(PaidAt);
        booking.CancelRooms([new RoomCancellation(room, 0m)], PaidAt.AddDays(1), "Changed plans");

        booking.IsFullyPaid.ShouldBeFalse();
        booking.CanBeReviewed(CheckOut).ShouldBeFalse();
    }
}
