using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;

namespace Rise.Domain.Tests.Bookings;

/// <summary>
/// when the guest gets the review e-mail, see <see cref="Booking.IsDueForReviewRequest"/>
/// </summary>
public class BookingReviewRequestShould
{
    private static readonly DateOnly CheckIn = new(2026, 10, 10);
    private static readonly DateOnly CheckOut = new(2026, 10, 12);
    private static readonly DateOnly DayAfter = CheckOut.AddDays(1);
    private static readonly DateTime PaidAt = new(2026, 10, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime SettledAt = new(2026, 10, 12, 11, 0, 0, DateTimeKind.Utc);

    // 2 nights at 100, 200 to pay
    private static Booking CreateBooking(decimal paid = 200m, bool settled = true, DateTime? settledAt = null)
    {
        var booking = new Booking("20261006-0042",
            new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium")),
            CheckIn, CheckOut, 2);
        var room = new Room("101", new RoomType("Standard Room"));
        booking.AddRoom(room, room.RoomType.AddRate("Standard", 100m));
        if (paid > 0)
            booking.AddPayment(paid).MarkAsPaid(PaidAt);
        if (settled)
            booking.Settle(settledAt ?? SettledAt);
        return booking;
    }

    [Fact]
    public void BeDueTheDayAfterTheCheckOut()
        => CreateBooking().IsDueForReviewRequest(DayAfter).ShouldBeTrue();

    [Fact]
    public void NotBeDueOnTheCheckOutDay()
        => CreateBooking().IsDueForReviewRequest(CheckOut).ShouldBeFalse();

    [Fact]
    public void StayDueForAWeekSoAMissedDayIsCaughtUp()
    {
        var booking = CreateBooking();

        booking.IsDueForReviewRequest(CheckOut.AddDays(Booking.ReviewRequestDays)).ShouldBeTrue();
        booking.IsDueForReviewRequest(CheckOut.AddDays(Booking.ReviewRequestDays + 1)).ShouldBeFalse();
    }

    [Fact]
    public void NotBeDueBeforeTheBillIsSettled()
        => CreateBooking(settled: false).IsDueForReviewRequest(DayAfter).ShouldBeFalse();

    [Fact]
    public void BeDueForAWeekAfterABillSettledLate()
    {
        var settledAt = SettledAt.AddDays(20);
        var settledOn = DateOnly.FromDateTime(settledAt);
        var booking = CreateBooking(settledAt: settledAt);

        booking.IsDueForReviewRequest(settledOn.AddDays(1)).ShouldBeTrue();
        booking.IsDueForReviewRequest(settledOn.AddDays(Booking.ReviewRequestDays)).ShouldBeTrue();
        booking.IsDueForReviewRequest(settledOn.AddDays(Booking.ReviewRequestDays + 1)).ShouldBeFalse();
    }

    [Fact]
    public void NotBeDueWhenTheSettledBillIsNotPaid()
        => CreateBooking(paid: 50m).IsDueForReviewRequest(DayAfter).ShouldBeFalse();

    [Fact]
    public void NotBeDueForAnErasedGuest()
    {
        var booking = CreateBooking();
        booking.Guest.Anonymize(SettledAt.AddHours(1));

        booking.IsDueForReviewRequest(DayAfter).ShouldBeFalse();
    }

    [Fact]
    public void NotBeDueOnceSent()
    {
        var booking = CreateBooking();
        booking.MarkReviewRequestSent(SettledAt.AddDays(1));

        booking.IsDueForReviewRequest(DayAfter).ShouldBeFalse();
        booking.ReviewRequestSentAt.ShouldBe(SettledAt.AddDays(1));
    }

    [Fact]
    public void RefuseToMarkItSentTwice()
    {
        var booking = CreateBooking();
        booking.MarkReviewRequestSent(SettledAt.AddDays(1));

        Should.Throw<InvalidOperationException>(() => booking.MarkReviewRequestSent(SettledAt.AddDays(2)));
    }

    [Fact]
    public void BeDueAgainWhenTheSendingFailed()
    {
        var booking = CreateBooking();
        booking.MarkReviewRequestSent(SettledAt.AddDays(1));

        booking.UndoReviewRequestSent();

        booking.IsDueForReviewRequest(DayAfter).ShouldBeTrue();
    }
}
