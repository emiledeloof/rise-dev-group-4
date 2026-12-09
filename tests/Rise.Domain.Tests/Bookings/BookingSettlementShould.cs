using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;

namespace Rise.Domain.Tests.Bookings;

public class BookingSettlementShould
{
    private static readonly DateTime SettledAt = new(2026, 10, 12, 10, 0, 0, DateTimeKind.Utc);

    private static Booking CreateBooking()
        => new("20261006-0042",
            new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium")),
            new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 12), 2);

    // a booking is cancelled when all its rooms are, so the tests that cancel need one
    private static BookingRoom AddRoom(Booking booking)
    {
        var room = new Room("101", new RoomType("Standard Room"));
        return booking.AddRoom(room, room.RoomType.AddRate("Standard", 100m));
    }

    [Fact]
    public void BeSettled()
    {
        var booking = CreateBooking();

        booking.Settle(SettledAt);

        booking.IsSettled.ShouldBeTrue();
        booking.SettledAt.ShouldBe(SettledAt);
    }

    // payments are recorded by the admin, settling never adds one
    [Fact]
    public void NotRecordAPaymentWhenSettled()
    {
        var booking = CreateBooking();

        booking.Settle(SettledAt);

        booking.Payments.ShouldBeEmpty();
    }

    [Fact]
    public void NotBeSettledTwice()
    {
        var booking = CreateBooking();
        booking.Settle(SettledAt);

        Action act = () => booking.Settle(SettledAt.AddHours(1));

        act.ShouldThrow<InvalidOperationException>();
        booking.SettledAt.ShouldBe(SettledAt);
    }

    [Fact]
    public void NotSettleACancelledBooking()
    {
        var booking = CreateBooking();
        var room = AddRoom(booking);
        booking.CancelRooms([new RoomCancellation(room, 0m)], SettledAt, "Guest is ill");

        Action act = () => booking.Settle(SettledAt);

        act.ShouldThrow<InvalidOperationException>();
        booking.IsSettled.ShouldBeFalse();
    }

    [Fact]
    public void NotBeCancelledOnceSettled()
    {
        var booking = CreateBooking();
        var room = AddRoom(booking);
        booking.Settle(SettledAt);

        Action act = () => booking.CancelRooms([new RoomCancellation(room, 0m)], SettledAt.AddDays(1), "Guest is ill");

        act.ShouldThrow<InvalidOperationException>();
        booking.IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public void RefuseNewBillLinesOnceSettled()
    {
        var booking = CreateBooking();
        booking.Settle(SettledAt);

        Action act = () => booking.AddBillLine("Minibar", 1, 8m, 22m);

        act.ShouldThrow<InvalidOperationException>();
    }

    [Fact]
    public void RefuseOnSitePaymentsOnceSettled()
    {
        var booking = CreateBooking();
        booking.Settle(SettledAt);

        Action act = () => booking.RecordPayment(10m, PaymentMethod.Cash, SettledAt.AddHours(1));

        act.ShouldThrow<InvalidOperationException>();
        booking.Payments.ShouldBeEmpty();
    }

    [Fact]
    public void ReopenASettledBill()
    {
        var booking = CreateBooking();
        booking.Settle(SettledAt);

        booking.UndoSettlement();

        booking.IsSettled.ShouldBeFalse();
        booking.SettledAt.ShouldBeNull();
    }

    [Fact]
    public void NotUndoASettlementThatWasNeverMade()
    {
        var booking = CreateBooking();

        Action act = () => booking.UndoSettlement();

        act.ShouldThrow<InvalidOperationException>();
    }

    // reopening exists to correct the bill, so lines and payments are accepted again
    [Fact]
    public void AcceptBillLinesAndPaymentsAgainOnceReopened()
    {
        var booking = CreateBooking();
        booking.Settle(SettledAt);
        booking.UndoSettlement();

        booking.AddBillLine("Minibar", 1, 8m, 22m);
        booking.RecordPayment(10m, PaymentMethod.Cash, SettledAt.AddHours(1));

        booking.BillLines.Count.ShouldBe(1);
        booking.Payments.Count.ShouldBe(1);
    }

    // ──────────────────────────────────────────────
    // copy of the guest on the closed bill (GDPR, the bill is kept 10 years)
    // ──────────────────────────────────────────────

    [Fact]
    public void CopyTheGuestOnTheBillWhenSettled()
    {
        var booking = CreateBooking();

        booking.Settle(SettledAt);

        booking.BilledName.ShouldBe("Jan Janssens");
        booking.BilledAddressLine1.ShouldBe("Koningstraat 12");
        booking.BilledAddressLine2.ShouldBeNull();
        booking.BilledCountry.ShouldBe("Belgium");
    }

    [Fact]
    public void LeaveTheCopyEmptyWhileTheBillIsOpen()
    {
        CreateBooking().BilledName.ShouldBeNull();
    }

    [Fact]
    public void KeepTheCopyAfterTheGuestIsErased()
    {
        var booking = CreateBooking();
        booking.Settle(SettledAt);

        booking.Guest.Anonymize(SettledAt.AddDays(1));

        booking.BilledName.ShouldBe("Jan Janssens");
    }

    [Fact]
    public void KeepTheCopyWhenAnErasedGuestsBillIsSettledAgain()
    {
        var booking = CreateBooking();
        booking.Settle(SettledAt);
        booking.Guest.Anonymize(SettledAt.AddDays(1));

        booking.UndoSettlement();
        booking.Settle(SettledAt.AddDays(2));

        // the erased guest has nothing left, the 1st copy is the only one
        booking.BilledName.ShouldBe("Jan Janssens");
    }

    /// <summary>
    /// the copy is only made when there is none, a later change on the guest must not rewrite the bill of this booking
    /// </summary>
    [Fact]
    public void KeepTheFirstCopyWhenSettledAgain()
    {
        var booking = CreateBooking();
        booking.Settle(SettledAt);
        booking.UndoSettlement();

        booking.Guest.Name = "Jan Peeters";
        booking.Settle(SettledAt.AddDays(1));

        booking.BilledName.ShouldBe("Jan Janssens");
    }

    // ──────────────────────────────────────────────
    // what was typed for this booking (the anonymous form never changes the guest)
    // ──────────────────────────────────────────────

    private static readonly GuestAddress TypedAddress = new("Stationsstraat 5", "Bus 1", "Belgium");

    [Fact]
    public void KeepWhatWasTypedForThisBooking()
    {
        var booking = CreateBooking();

        booking.RecordBooker(" Marie Peeters ", " +32 499 99 99 99 ", TypedAddress);

        booking.BilledName.ShouldBe("Marie Peeters");
        booking.ContactPhone.ShouldBe("+32 499 99 99 99");
        booking.BilledAddressLine1.ShouldBe("Stationsstraat 5");
        booking.BilledAddressLine2.ShouldBe("Bus 1");
        booking.BilledCountry.ShouldBe("Belgium");
        booking.ContactName.ShouldBe("Marie Peeters");
        booking.ContactPhoneOrGuest.ShouldBe("+32 499 99 99 99");
        // ! the guest is not touched
        booking.Guest.Name.ShouldBe("Jan Janssens");
    }

    [Fact]
    public void PutTheBookerOnTheBillNotTheFirstBookerOfTheEmail()
    {
        var booking = CreateBooking();
        booking.RecordBooker("Marie Peeters", "+32 499 99 99 99", TypedAddress);

        booking.Settle(SettledAt);

        booking.BilledName.ShouldBe("Marie Peeters");
        booking.BilledAddressLine1.ShouldBe("Stationsstraat 5");
    }

    [Fact]
    public void FallBackToTheGuestForABookingMadeBeforeTheBookerWasKept()
    {
        var booking = CreateBooking();

        booking.ContactName.ShouldBe("Jan Janssens");
        booking.ContactPhoneOrGuest.ShouldBe(booking.Guest.Phone);
    }

    [Fact]
    public void NotChangeTheBookerOfASettledBill()
    {
        var booking = CreateBooking();
        booking.Settle(SettledAt);

        Should.Throw<InvalidOperationException>(() => booking.RecordBooker("Marie Peeters", "+32 499 99 99 99", TypedAddress));
    }

    [Fact]
    public void ForgetThePhoneButKeepTheBillWhenItMustBeKept()
    {
        var booking = CreateBooking();
        booking.RecordBooker("Marie Peeters", "+32 499 99 99 99", TypedAddress);

        booking.ForgetBooker(keepForBilling: true);

        booking.ContactPhone.ShouldBeNull();
        booking.BilledName.ShouldBe("Marie Peeters");
        booking.BilledAddressLine1.ShouldBe("Stationsstraat 5");
    }

    [Fact]
    public void ForgetEverythingTypedWhenNoBillMustBeKept()
    {
        var booking = CreateBooking();
        booking.RecordBooker("Marie Peeters", "+32 499 99 99 99", TypedAddress);

        booking.ForgetBooker(keepForBilling: false);

        booking.ContactPhone.ShouldBeNull();
        booking.BilledName.ShouldBeNull();
        booking.BilledAddressLine1.ShouldBeNull();
        booking.BilledAddressLine2.ShouldBeNull();
        booking.BilledCountry.ShouldBeNull();
    }

    // ──────────────────────────────────────────────
    // which bookings keep the guest when he is erased (a bill or money, kept 10 years)
    // ──────────────────────────────────────────────

    private static void CancelAll(Booking booking)
        => booking.CancelRooms(booking.Rooms.Select(x => new RoomCancellation(x, 0m)).ToList(), SettledAt, "Changed plans");

    [Fact]
    public void NeedTheGuestForTheBillOfAStay()
    {
        var booking = CreateBooking();
        AddRoom(booking);

        booking.NeedsGuestForBilling.ShouldBeTrue();
    }

    [Fact]
    public void NeedTheGuestForTheDepositOfACancelledBooking()
    {
        var booking = CreateBooking();
        AddRoom(booking);
        booking.AddPayment(50m).MarkAsPaid(SettledAt);
        CancelAll(booking);

        booking.NeedsGuestForBilling.ShouldBeTrue();
    }

    [Fact]
    public void NotNeedTheGuestForACancelledBookingWithoutPayment()
    {
        var booking = CreateBooking();
        AddRoom(booking);
        CancelAll(booking);

        booking.NeedsGuestForBilling.ShouldBeFalse();
    }

    [Fact]
    public void KeepTheGuestOnAnOpenBill()
    {
        var booking = CreateBooking();

        booking.KeepGuestForBilling();

        booking.IsSettled.ShouldBeFalse();
        booking.BilledName.ShouldBe("Jan Janssens");
        booking.BilledCountry.ShouldBe("Belgium");
    }

    [Fact]
    public void KeepTheCopyMadeBeforeTheErasureWhenSettledAfter()
    {
        var booking = CreateBooking();
        booking.KeepGuestForBilling();
        booking.Guest.Anonymize(SettledAt);

        booking.Settle(SettledAt.AddDays(1));

        booking.BilledName.ShouldBe("Jan Janssens");
    }

    [Fact]
    public void NotCopyAnErasedGuest()
    {
        var booking = CreateBooking();
        booking.Guest.Anonymize(SettledAt);

        Should.Throw<InvalidOperationException>(booking.KeepGuestForBilling);
    }
}
