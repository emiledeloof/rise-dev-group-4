using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;

namespace Rise.Domain.Tests.Bookings;

/// <summary>
/// the 15 minutes of an e-mailed payment link, <see cref="Payment.MarkLinkSent"/> and <see cref="Booking.ExpirePaymentLink"/>
/// </summary>
public class PaymentLinkExpiryShould
{
    private static readonly DateTime SentAt = new(2026, 10, 1, 9, 0, 0, DateTimeKind.Utc);

    private static (Booking Booking, Payment Payment) CreateBookingWithLink(
        BookingPaymentOption paymentOption = BookingPaymentOption.Stripe,
        DateOnly? checkIn = null)
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 2));
        var rate = room.RoomType.AddRate("Standard", 100m);
        var booking = new Booking("20261001-SVM-000001",
            new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium")),
            checkIn ?? new DateOnly(2026, 10, 10),
            (checkIn ?? new DateOnly(2026, 10, 10)).AddDays(2),
            2,
            paymentOption: paymentOption);
        booking.AddRoom(room, rate);
        var payment = booking.AddPayment(50m, "cs_test_1", "https://checkout.stripe.com/c/pay/cs_test_1");
        return (booking, payment);
    }

    [Fact]
    public void KeepTheLinkValidFor15MinutesOnceSent()
    {
        var (_, payment) = CreateBookingWithLink();

        payment.MarkLinkSent(SentAt);

        payment.LinkExpiresAt.ShouldBe(SentAt.AddMinutes(15));
    }

    [Fact]
    public void RefuseToSendAPaidLink()
    {
        var (_, payment) = CreateBookingWithLink();
        payment.MarkAsPaid(SentAt);

        Should.Throw<InvalidOperationException>(() => payment.MarkLinkSent(SentAt));
    }

    [Fact]
    public void GiveTheRoomsBackWhenNothingIsPaid()
    {
        var (booking, payment) = CreateBookingWithLink();
        payment.MarkLinkSent(SentAt);

        var released = booking.ExpirePaymentLink(payment, SentAt.AddMinutes(16));

        released.ShouldBeTrue();
        booking.IsCancelled.ShouldBeTrue();
        booking.Rooms.ShouldHaveSingleItem().RefundAmount.ShouldBe(0m);
    }

    [Fact]
    public void KeepTheRoomsWhenSomethingIsPaid()
    {
        var (booking, payment) = CreateBookingWithLink();
        booking.RecordPayment(20m, PaymentMethod.Cash, SentAt);
        payment.MarkLinkSent(SentAt);

        var released = booking.ExpirePaymentLink(payment, SentAt.AddMinutes(16));

        released.ShouldBeFalse();
        booking.IsCancelled.ShouldBeFalse();
    }

    [Theory]
    [InlineData(BookingPaymentOption.PayOnSite)]
    [InlineData(BookingPaymentOption.NoPaymentYet)]
    public void KeepTheRoomsOfABookingThatIsNotPaidOnline(BookingPaymentOption paymentOption)
    {
        // eg the guest pays on arrival and gets a link for an extra, not paying it must not cancel the stay
        var (booking, payment) = CreateBookingWithLink(paymentOption);
        payment.MarkLinkSent(SentAt);

        var released = booking.ExpirePaymentLink(payment, SentAt.AddMinutes(16));

        released.ShouldBeFalse();
        booking.IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public void KeepTheRoomsOfAStayThatHasStarted()
    {
        // arrival on the day the link is sent
        var (booking, payment) = CreateBookingWithLink(checkIn: DateOnly.FromDateTime(SentAt));
        payment.MarkLinkSent(SentAt);

        var released = booking.ExpirePaymentLink(payment, SentAt.AddMinutes(16));

        released.ShouldBeFalse();
        booking.IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public void RefuseToExpireALinkThatIsStillValid()
    {
        var (booking, payment) = CreateBookingWithLink();
        payment.MarkLinkSent(SentAt);

        Should.Throw<InvalidOperationException>(() => booking.ExpirePaymentLink(payment, SentAt.AddMinutes(10)));
        booking.IsCancelled.ShouldBeFalse();
    }
}
