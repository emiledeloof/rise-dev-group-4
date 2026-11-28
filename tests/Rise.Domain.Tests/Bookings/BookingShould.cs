using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Promotions;
using Rise.Domain.Rooms;

namespace Rise.Domain.Tests.Bookings;

public class BookingShould
{
    private static readonly DateOnly CheckIn = new(2026, 10, 10);
    private static readonly DateOnly CheckOut = new(2026, 10, 12);

    private static Guest CreateGuest()
        => new("Jan Janssens", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium"));

    [Fact]
    public void BeCreated()
    {
        var guest = CreateGuest();

        var booking = new Booking("20261006-0042", guest, CheckIn, CheckOut, 2);

        booking.BookingNumber.ShouldBe("20261006-0042");
        booking.Guest.ShouldBe(guest);
        booking.CheckIn.ShouldBe(CheckIn);
        booking.CheckOut.ShouldBe(CheckOut);
        booking.Adults.ShouldBe(2);
    }

    [Fact]
    public void DefaultToEnglishLanguage()
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);

        booking.Language.ShouldBe("en");
    }

    [Theory]
    [InlineData("nl", "nl")]
    [InlineData("DE", "de")]
    [InlineData(" fr ", "fr")]
    public void StoreLanguageInLowerCase(string language, string expected)
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2, language);

        booking.Language.ShouldBe(expected);
    }

    [Theory]
    [InlineData("es")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void RejectUnsupportedLanguage(string? language)
    {
        Action act = () => new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2, language!);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void GetAnUnguessableAccessToken()
    {
        var first = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);
        var second = new Booking("20261006-0043", CreateGuest(), CheckIn, CheckOut, 2);

        first.AccessToken.ShouldMatch("^[0-9a-f]{32}$");
        first.AccessToken.ShouldNotBe(second.AccessToken);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NotBeCreatedWithoutGuests(int adults)
    {
        Action act = () => new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, adults);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void CopyTheRateNameWhenAddingARoom()
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));
        var rate = room.RoomType.AddRate("Standard", 79m);
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 1);

        var bookingRoom = booking.AddRoom(room, rate);

        bookingRoom.RateName.ShouldBe("Standard");

        rate.Name = "Saver";
        bookingRoom.RateName.ShouldBe("Standard");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("")]
    public void NotBeCreatedWithAnInvalidBookingNumber(string? bookingNumber)
    {
        Action act = () => new Booking(bookingNumber!, CreateGuest(), CheckIn, CheckOut, 2);

        act.ShouldThrow<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NotBeCreatedWhenCheckOutIsNotAfterCheckIn(int nights)
    {
        Action act = () => new Booking("20261006-0042", CreateGuest(), CheckIn, CheckIn.AddDays(nights), 2);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void CopyThePriceOfTheRateWhenAddingARoom()
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));
        var rate = room.RoomType.AddRate("Standard", 79m);
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);

        var bookingRoom = booking.AddRoom(room, rate);

        booking.Rooms.ShouldHaveSingleItem().ShouldBe(bookingRoom);
        bookingRoom.PricePerNight.ShouldBe(79m);

        rate.PricePerNight = 99m;
        bookingRoom.PricePerNight.ShouldBe(79m);
    }

    [Fact]
    public void KeepThePricePassedWhenAddingARoom()
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));
        var rate = room.RoomType.AddRate("Standard", 79m);
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);

        var bookingRoom = booking.AddRoom(room, rate, 94.80m);

        bookingRoom.PricePerNight.ShouldBe(94.80m);
        rate.PricePerNight.ShouldBe(79m);
    }

    [Fact]
    public void NotAddARoomWithARateOfAnotherRoomType()
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));
        var otherRoom = new Room("102", new RoomType("Double Room"));
        var otherRate = otherRoom.RoomType.AddRate("Standard", 109m);
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);

        Action act = () => booking.AddRoom(room, otherRate);

        act.ShouldThrow<ArgumentException>();
        booking.Rooms.ShouldBeEmpty();
    }

    [Fact]
    public void BookTwoRoomsOfTheSameTypeWithTheSameRate()
    {
        var deluxe = new RoomType("Deluxe Room");
        var rate = deluxe.AddRate("Standard", 175m);
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 4);

        booking.AddRoom(new Room("104", deluxe), rate);
        booking.AddRoom(new Room("105", deluxe), rate);

        booking.Rooms.Count.ShouldBe(2);
        booking.Rooms.ShouldAllBe(x => x.Rate == rate);
    }

    [Fact]
    public void NotAddTheSameRoomTwice()
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));
        var rate = room.RoomType.AddRate("Standard", 79m);
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);
        booking.AddRoom(room, rate);

        Action act = () => booking.AddRoom(room, rate);

        act.ShouldThrow<ArgumentException>();
        booking.Rooms.Count.ShouldBe(1);
    }

    /// <summary>
    /// ! the booking keeps the cancellation policy valid at booking time, a later change on the rate doesnt touch it
    /// </summary>
    [Fact]
    public void CopyTheCancellationPolicyOfTheRateWhenAddingARoom()
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));
        var rate = room.RoomType.AddRate("Flexible", 79m);
        var policy = new RefundPolicy("Flexible", 45, 10, 30);
        rate.MakeRefundable(policy);
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);

        var bookingRoom = booking.AddRoom(room, rate);

        bookingRoom.CancellationPolicy.ShouldBe(CancellationPolicy.Refundable);
        bookingRoom.FullRefundDays.ShouldBe(45);
        bookingRoom.PartialRefundDays.ShouldBe(10);
        bookingRoom.PartialRefundPercent.ShouldBe(30);

        // the admin changes the policy and the rate after the booking
        policy.Update("Flexible", 60, 10, 0);
        rate.MakeNonRefundable();

        bookingRoom.CancellationPolicy.ShouldBe(CancellationPolicy.Refundable);
        bookingRoom.FullRefundDays.ShouldBe(45);
        bookingRoom.PartialRefundPercent.ShouldBe(30);
    }

    [Fact]
    public void CopyNoRefundRulesForANonRefundableRate()
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));
        var rate = room.RoomType.AddRate("Non-refundable", 79m);
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);

        var bookingRoom = booking.AddRoom(room, rate);

        bookingRoom.CancellationPolicy.ShouldBe(CancellationPolicy.NonRefundable);
        bookingRoom.FullRefundDays.ShouldBe(0);
        bookingRoom.PartialRefundPercent.ShouldBe(0);
    }

    private static readonly DateTime CancelledAt = new(2026, 10, 5, 8, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// a booking for 2 guests, room A (120 for the stay, fits 2) and room B (80 for the stay, fits 1), 200 paid
    /// </summary>
    private static (Booking Booking, BookingRoom A, BookingRoom B) CreatePaidBookingWithTwoRooms(decimal paid = 200m, int adults = 2)
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, adults);
        var roomA = new Room("101", new RoomType("Double Room"));
        var roomB = new Room("102", new RoomType("Single Room", maxGuests: 1));
        var a = booking.AddRoom(roomA, roomA.RoomType.AddRate("Flexible", 60m));
        var b = booking.AddRoom(roomB, roomB.RoomType.AddRate("Flexible", 40m));
        booking.AddPayment(paid).MarkAsPaid(new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc));
        return (booking, a, b);
    }

    private static void ShouldBeUntouched(Booking booking, int adults = 2)
    {
        booking.ActiveRooms.Count.ShouldBe(booking.Rooms.Count);
        booking.RefundedAmount.ShouldBe(0m);
        booking.Adults.ShouldBe(adults);
    }

    [Fact]
    public void CancelOneRoomAndKeepTheOthersActive()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms();

        booking.CancelRooms([new RoomCancellation(b, 40m)], CancelledAt, "  Guest is ill  ");

        b.IsCancelled.ShouldBeTrue();
        b.CancelledAt.ShouldBe(CancelledAt);
        b.CancellationReason.ShouldBe("Guest is ill");
        b.RefundAmount.ShouldBe(40m);
        a.IsCancelled.ShouldBeFalse();
        a.RefundAmount.ShouldBeNull();
        booking.ActiveRooms.ShouldBe([a]);
        booking.IsPartiallyCancelled.ShouldBeTrue();
        booking.IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public void BeCancelledWhenAllRoomsAreCancelledAtOnce()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms();

        booking.CancelRooms([new RoomCancellation(a, 120m), new RoomCancellation(b, 0m)], CancelledAt, "Guest is ill");

        booking.IsCancelled.ShouldBeTrue();
        booking.IsPartiallyCancelled.ShouldBeFalse();
        booking.ActiveRooms.ShouldBeEmpty();
        booking.RefundedAmount.ShouldBe(120m);
    }

    [Fact]
    public void BeCancelledWhenTheLastRoomIsCancelledLater()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms();
        var later = CancelledAt.AddDays(3);

        booking.CancelRooms([new RoomCancellation(b, 40m)], CancelledAt, "Guest is ill");
        booking.CancelRooms([new RoomCancellation(a, 60m)], later, "Trip is off");

        booking.IsCancelled.ShouldBeTrue();
        booking.RefundedAmount.ShouldBe(100m);
        // * each room keeps its own cancellation
        b.CancelledAt.ShouldBe(CancelledAt);
        b.CancellationReason.ShouldBe("Guest is ill");
        a.CancelledAt.ShouldBe(later);
        a.CancellationReason.ShouldBe("Trip is off");
    }

    [Fact]
    public void KeepItsTermsWhenCancelled()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms();

        booking.CancelRooms([new RoomCancellation(a, 0m), new RoomCancellation(b, 0m)], CancelledAt, "Guest is ill");

        booking.CheckIn.ShouldBe(CheckIn);
        booking.CheckOut.ShouldBe(CheckOut);
        booking.Rooms.Count.ShouldBe(2);
        a.PricePerNight.ShouldBe(60m);
        booking.Payments.Single().IsPaid.ShouldBeTrue();
    }

    [Fact]
    public void NotCancelWithoutRooms()
    {
        var (booking, _, _) = CreatePaidBookingWithTwoRooms();

        Action act = () => booking.CancelRooms([], CancelledAt, "Guest is ill");

        act.ShouldThrow<ArgumentException>();
        ShouldBeUntouched(booking);
    }

    [Fact]
    public void NotCancelTheSameRoomTwiceInOneCancellation()
    {
        var (booking, a, _) = CreatePaidBookingWithTwoRooms();

        Action act = () => booking.CancelRooms([new RoomCancellation(a, 1m), new RoomCancellation(a, 1m)], CancelledAt, "Guest is ill");

        act.ShouldThrow<ArgumentException>();
        ShouldBeUntouched(booking);
    }

    [Fact]
    public void NotCancelARoomOfAnotherBooking()
    {
        var (booking, a, _) = CreatePaidBookingWithTwoRooms();
        var (_, otherRoom, _) = CreatePaidBookingWithTwoRooms();

        Action act = () => booking.CancelRooms([new RoomCancellation(a, 1m), new RoomCancellation(otherRoom, 0m)], CancelledAt, "Guest is ill");

        act.ShouldThrow<ArgumentException>();
        ShouldBeUntouched(booking);
    }

    [Fact]
    public void NotCancelARoomTwice()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, 10m)], CancelledAt, "Guest is ill");

        Action act = () => booking.CancelRooms([new RoomCancellation(a, 5m), new RoomCancellation(b, 5m)], CancelledAt.AddDays(1), "Again");

        act.ShouldThrow<InvalidOperationException>();
        // * the 1st cancellation is kept and the other room of the refused selection stays active
        b.CancellationReason.ShouldBe("Guest is ill");
        b.RefundAmount.ShouldBe(10m);
        a.IsCancelled.ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NotCancelWithoutReason(string? reason)
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();

        Action act = () => booking.CancelRooms([new RoomCancellation(b, 0m)], CancelledAt, reason!);

        act.ShouldThrow<ArgumentException>();
        ShouldBeUntouched(booking);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(80.01)]
    public void NotRefundOutsideThePriceOfTheRoom(decimal refund)
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms();

        // the valid 1st room proves nothing is changed when a later room is refused
        Action act = () => booking.CancelRooms([new RoomCancellation(a, 10m), new RoomCancellation(b, refund)], CancelledAt, "Guest is ill");

        act.ShouldThrow<ArgumentException>();
        ShouldBeUntouched(booking);
    }

    [Fact]
    public void RefundExactlyThePriceOfTheRoom()
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();

        booking.CancelRooms([new RoomCancellation(b, 80m)], CancelledAt, "Guest is ill");

        b.RefundAmount.ShouldBe(80m);
    }

    [Fact]
    public void NotRefundMoreThanTheDepositPaid()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms(paid: 100m);

        Action act = () => booking.CancelRooms([new RoomCancellation(a, 60m), new RoomCancellation(b, 40.01m)], CancelledAt, "Guest is ill");

        act.ShouldThrow<ArgumentException>();
        ShouldBeUntouched(booking);
    }

    [Fact]
    public void NotRefundMoreThanPaidOverSeveralCancellations()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms(paid: 100m);
        booking.CancelRooms([new RoomCancellation(b, 80m)], CancelledAt, "Guest is ill");

        Action act = () => booking.CancelRooms([new RoomCancellation(a, 20.01m)], CancelledAt, "Trip is off");

        act.ShouldThrow<ArgumentException>();
        a.IsCancelled.ShouldBeFalse();
        booking.RefundedAmount.ShouldBe(80m);
    }

    [Fact]
    public void RefundWhatIsLeftOverSeveralCancellations()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms(paid: 100m);
        booking.CancelRooms([new RoomCancellation(b, 80m)], CancelledAt, "Guest is ill");

        booking.CancelRooms([new RoomCancellation(a, 20m)], CancelledAt, "Trip is off");

        booking.RefundedAmount.ShouldBe(100m);
    }

    [Fact]
    public void NotRefundAnUnpaidPayment()
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);
        var room = new Room("101", new RoomType("Double Room"));
        var bookingRoom = booking.AddRoom(room, room.RoomType.AddRate("Flexible", 60m));
        booking.AddPayment(120m);

        Action act = () => booking.CancelRooms([new RoomCancellation(bookingRoom, 1m)], CancelledAt, "Guest is ill");

        booking.PaidAmount.ShouldBe(0m);
        act.ShouldThrow<ArgumentException>();
        bookingRoom.IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public void NotKeepMoreGuestsThanTheRemainingRoomsFit()
    {
        // 2 guests, only room B that fits 1 stays
        var (booking, a, _) = CreatePaidBookingWithTwoRooms();

        Action act = () => booking.CancelRooms([new RoomCancellation(a, 0m)], CancelledAt, "Guest is ill");

        act.ShouldThrow<ArgumentException>();
        ShouldBeUntouched(booking);
    }

    [Fact]
    public void NotAcceptANewGuestCountAboveTheRemainingCapacity()
    {
        var (booking, a, _) = CreatePaidBookingWithTwoRooms(adults: 3);

        Action act = () => booking.CancelRooms([new RoomCancellation(a, 0m)], CancelledAt, "Guest is ill", adults: 2);

        act.ShouldThrow<ArgumentException>();
        ShouldBeUntouched(booking, adults: 3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NotAcceptANewGuestCountBelowOne(int adults)
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();

        Action act = () => booking.CancelRooms([new RoomCancellation(b, 0m)], CancelledAt, "Guest is ill", adults);

        act.ShouldThrow<ArgumentException>();
        ShouldBeUntouched(booking);
    }

    [Fact]
    public void SaveTheNewGuestCountOfTheRemainingRooms()
    {
        var (booking, a, _) = CreatePaidBookingWithTwoRooms();

        booking.CancelRooms([new RoomCancellation(a, 0m)], CancelledAt, "Guest is ill", adults: 1);

        booking.Adults.ShouldBe(1);
    }

    [Fact]
    public void KeepTheGuestCountWhenGuestsStillFit()
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();

        booking.CancelRooms([new RoomCancellation(b, 0m)], CancelledAt, "Guest is ill");

        booking.Adults.ShouldBe(2);
    }

    /// <summary>
    /// with no rooms left the nb of guests is only history, even when a new nb is sent
    /// </summary>
    [Fact]
    public void KeepTheGuestCountWhenCancellingAllRooms()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms(adults: 3);

        booking.CancelRooms([new RoomCancellation(a, 0m), new RoomCancellation(b, 0m)], CancelledAt, "Guest is ill", adults: 1);

        booking.Adults.ShouldBe(3);
    }

    [Fact]
    public void NotCountDeletedRoomsAsActive()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms();
        a.IsDeleted = true;

        booking.ActiveRooms.ShouldBe([b]);

        booking.CancelRooms([new RoomCancellation(b, 0m)], CancelledAt, "Guest is ill");

        // the deleted room doesn't keep the booking open
        booking.IsCancelled.ShouldBeTrue();
    }

    [Fact]
    public void NotBeCancelledWithoutRooms()
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);

        booking.IsCancelled.ShouldBeFalse();
        booking.IsPartiallyCancelled.ShouldBeFalse();
    }

    [Fact]
    public void CalculateNightsAndRoomTotal()
    {
        var (booking, a, _) = CreatePaidBookingWithTwoRooms();

        booking.Nights.ShouldBe(2);
        a.TotalPrice.ShouldBe(120m);
    }

    [Fact]
    public void ChangeTheAmountOfAnUnpaidPayment()
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);
        var payment = booking.AddPayment(200m);

        payment.ChangeAmount(120m);

        payment.Amount.ShouldBe(120m);
    }

    [Fact]
    public void NotChangeTheAmountOfAPaidPayment()
    {
        var (booking, _, _) = CreatePaidBookingWithTwoRooms();
        var payment = booking.Payments.Single();

        Action act = () => payment.ChangeAmount(120m);

        act.ShouldThrow<InvalidOperationException>();
        payment.Amount.ShouldBe(200m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NotChangeThePaymentToANonPositiveAmount(decimal amount)
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);
        var payment = booking.AddPayment(200m);

        Action act = () => payment.ChangeAmount(amount);

        act.ShouldThrow<ArgumentException>();
        payment.Amount.ShouldBe(200m);
    }

    [Fact]
    public void KeepTheVatPercentageOfARoom()
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));
        var rate = room.RoomType.AddRate("Standard", 79m);
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 1);

        var bookingRoom = booking.AddRoom(room, rate, 86.90m, vatPercentage: 10m);

        bookingRoom.VatPercentage.ShouldBe(10m);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    public void NotAddARoomWithAVatPercentageOutOfRange(decimal vatPercentage)
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));
        var rate = room.RoomType.AddRate("Standard", 79m);
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 1);

        Action act = () => booking.AddRoom(room, rate, vatPercentage: vatPercentage);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void AddABillLine()
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 1);

        var line = booking.AddBillLine("  Minibar ", 3, 6.50m, 22m);

        booking.BillLines.ShouldHaveSingleItem().ShouldBe(line);
        line.Description.ShouldBe("Minibar");
        line.Total.ShouldBe(19.50m);
    }

    [Fact]
    public void NotAddABillLineToACancelledBooking()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(a, 0m), new RoomCancellation(b, 0m)], CancelledAt, "Guest is ill");

        Action act = () => booking.AddBillLine("Minibar", 1, 5m, 22m);

        act.ShouldThrow<InvalidOperationException>();
        booking.BillLines.ShouldBeEmpty();
    }

    [Fact]
    public void AddABillLineToAPartlyCancelledBooking()
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, 0m)], CancelledAt, "Guest is ill");

        var line = booking.AddBillLine("Minibar", 1, 5m, 22m);

        booking.BillLines.ShouldHaveSingleItem().ShouldBe(line);
    }

    [Fact]
    public void RecordAnOnSitePaymentAsPaid()
    {
        var (booking, _, _) = CreatePaidBookingWithTwoRooms();
        var paidAt = new DateTime(2026, 10, 12, 9, 0, 0, DateTimeKind.Utc);

        var payment = booking.RecordPayment(19.50m, PaymentMethod.Cash, paidAt, "Receipt 0042");

        booking.Payments.ShouldContain(payment);
        payment.IsPaid.ShouldBeTrue();
        payment.IsOnSite.ShouldBeTrue();
        payment.PaidAt.ShouldBe(paidAt);
        booking.PaidAmount.ShouldBe(219.50m);
        booking.OnSitePaidAmount.ShouldBe(19.50m);
    }

    [Fact]
    public void NotRecordAPaymentOnACancelledBooking()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(a, 0m), new RoomCancellation(b, 0m)], CancelledAt, "Guest is ill");

        Action act = () => booking.RecordPayment(10m, PaymentMethod.Cash, CancelledAt);

        act.ShouldThrow<InvalidOperationException>();
        booking.Payments.Count.ShouldBe(1);
    }

    [Fact]
    public void LeaveDeletedOnSitePaymentsOutOfThePaidAmount()
    {
        var (booking, _, _) = CreatePaidBookingWithTwoRooms();
        var payment = booking.RecordPayment(19.50m, PaymentMethod.CardTerminal, CancelledAt);

        payment.IsDeleted = true;

        booking.PaidAmount.ShouldBe(200m);
        booking.OnSitePaidAmount.ShouldBe(0m);
    }

    /// <summary>
    /// a new checkout after a cancellation charges only the remaining rooms, the webhook compares the payment with this
    /// </summary>
    [Fact]
    public void LeaveCancelledRoomsOutOfTheActiveAmount()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms();
        booking.ActiveAmount.ShouldBe(200m);

        booking.CancelRooms([new RoomCancellation(b, 0m)], CancelledAt, "Guest is ill");

        booking.ActiveAmount.ShouldBe(a.TotalPrice);
    }

    [Fact]
    public void WaitForARefundDecision()
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();

        booking.CancelRooms([new RoomCancellation(b, null)], CancelledAt, "Cancelled by the guest");

        b.NeedsRefundDecision.ShouldBeTrue();
        b.HasOpenRefund.ShouldBeFalse();
        booking.RefundedAmount.ShouldBe(0m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(40)]
    public void TakeTheRefundTheAdminDecides(decimal amount)
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, null)], CancelledAt, "Cancelled by the guest");

        booking.DecideRefund(b, amount);

        b.NeedsRefundDecision.ShouldBeFalse();
        b.RefundAmount.ShouldBe(amount);
        booking.RefundOpenAmount.ShouldBe(amount);
    }

    [Fact]
    public void RefuseARefundDecisionOutsideTheLimits()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, null)], CancelledAt, "Cancelled by the guest");

        Should.Throw<ArgumentException>(() => booking.DecideRefund(b, -1m));
        Should.Throw<ArgumentException>(() => booking.DecideRefund(b, b.DiscountedTotal + 0.01m));
        // not cancelled
        Should.Throw<InvalidOperationException>(() => booking.DecideRefund(a, 10m));
        b.NeedsRefundDecision.ShouldBeTrue();
    }

    [Fact]
    public void NotDecideARefundTwice()
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, 40m)], CancelledAt, "Guest is ill");

        Should.Throw<InvalidOperationException>(() => booking.DecideRefund(b, 10m));
        b.RefundAmount.ShouldBe(40m);
    }

    [Fact]
    public void NotSettleBeforeTheRefundIsDecided()
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, null)], CancelledAt, "Cancelled by the guest");
        Should.Throw<InvalidOperationException>(() => booking.Settle(CancelledAt));

        booking.DecideRefund(b, 0m);
        booking.Settle(CancelledAt);

        booking.IsSettled.ShouldBeTrue();
    }

    private static readonly DateOnly RefundPaidOn = new(2026, 10, 7);

    [Fact]
    public void RecordAPaidRefund()
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, 40m)], CancelledAt, "Guest is ill");
        b.HasOpenRefund.ShouldBeTrue();
        booking.RefundOpenAmount.ShouldBe(40m);

        booking.RecordRefundPayment(b, RefundPaidOn, 40m, "  Stripe re_123  ");

        b.IsRefundPaid.ShouldBeTrue();
        b.HasOpenRefund.ShouldBeFalse();
        b.RefundPaidOn.ShouldBe(RefundPaidOn);
        b.RefundPaidAmount.ShouldBe(40m);
        b.RefundNote.ShouldBe("Stripe re_123");
        booking.RefundPaidTotal.ShouldBe(40m);
        booking.RefundOpenAmount.ShouldBe(0m);
    }

    [Fact]
    public void CountThePaidAmountWhenItDiffersFromTheDecidedRefund()
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, 40m)], CancelledAt, "Guest is ill");

        booking.RecordRefundPayment(b, RefundPaidOn, 60m);

        b.RefundAmount.ShouldBe(40m);
        b.EffectiveRefund.ShouldBe(60m);
        booking.RefundedAmount.ShouldBe(60m);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void KeepNoNoteWhenItIsEmpty(string? note)
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, 40m)], CancelledAt, "Guest is ill");

        booking.RecordRefundPayment(b, RefundPaidOn, 40m, note);

        b.RefundNote.ShouldBeNull();
    }

    [Fact]
    public void NotRecordARefundForARoomThatIsNotCancelled()
    {
        var (booking, a, _) = CreatePaidBookingWithTwoRooms();

        Action act = () => booking.RecordRefundPayment(a, RefundPaidOn, 10m);

        act.ShouldThrow<InvalidOperationException>();
        a.IsRefundPaid.ShouldBeFalse();
    }

    [Fact]
    public void NotRecordARefundWhenNoRefundWasDecided()
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, 0m)], CancelledAt, "Guest is ill");

        Action act = () => booking.RecordRefundPayment(b, RefundPaidOn, 10m);

        act.ShouldThrow<InvalidOperationException>();
    }

    [Fact]
    public void NotRecordARefundTwice()
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, 40m)], CancelledAt, "Guest is ill");
        booking.RecordRefundPayment(b, RefundPaidOn, 40m);

        Action act = () => booking.RecordRefundPayment(b, RefundPaidOn.AddDays(1), 30m);

        act.ShouldThrow<InvalidOperationException>();
        b.RefundPaidAmount.ShouldBe(40m);
    }

    [Fact]
    public void NotRecordARefundOfAnotherBooking()
    {
        var (booking, _, _) = CreatePaidBookingWithTwoRooms();
        var (other, _, otherRoom) = CreatePaidBookingWithTwoRooms();
        other.CancelRooms([new RoomCancellation(otherRoom, 40m)], CancelledAt, "Guest is ill");

        Action act = () => booking.RecordRefundPayment(otherRoom, RefundPaidOn, 40m);

        act.ShouldThrow<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(80.01)]
    public void NotRecordARefundOutsideThePriceOfTheRoom(decimal amount)
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, 40m)], CancelledAt, "Guest is ill");

        Action act = () => booking.RecordRefundPayment(b, RefundPaidOn, amount);

        act.ShouldThrow<ArgumentException>();
        b.IsRefundPaid.ShouldBeFalse();
    }

    [Fact]
    public void NotRecordMoreRefundsThanPaid()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms(paid: 100m);
        booking.CancelRooms([new RoomCancellation(a, 60m), new RoomCancellation(b, 40m)], CancelledAt, "Guest is ill");

        Action act = () => booking.RecordRefundPayment(b, RefundPaidOn, 40.01m);

        act.ShouldThrow<ArgumentException>();
        b.IsRefundPaid.ShouldBeFalse();
    }

    [Fact]
    public void NotRecordARefundWithATooLongNote()
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, 40m)], CancelledAt, "Guest is ill");

        Action act = () => booking.RecordRefundPayment(b, RefundPaidOn, 40m, new string('x', Booking.RefundNoteMaxLength + 1));

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void OpenTheRefundAgainWhenThePaymentIsUndone()
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, 40m)], CancelledAt, "Guest is ill");
        booking.RecordRefundPayment(b, RefundPaidOn, 60m, "Bank transfer");

        booking.UndoRefundPayment(b);

        b.IsRefundPaid.ShouldBeFalse();
        b.HasOpenRefund.ShouldBeTrue();
        b.RefundPaidAmount.ShouldBeNull();
        b.RefundNote.ShouldBeNull();
        b.RefundAmount.ShouldBe(40m);
        booking.RefundedAmount.ShouldBe(40m);
    }

    [Fact]
    public void NotUndoARefundPaymentWhenTheRefundsWouldExceedThePaidAmount()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms(paid: 100m, adults: 1);
        booking.CancelRooms([new RoomCancellation(a, 100m)], CancelledAt, "Guest is ill");
        booking.RecordRefundPayment(a, RefundPaidOn, 60m);
        booking.CancelRooms([new RoomCancellation(b, 40m)], CancelledAt, "Trip is off");

        Action act = () => booking.UndoRefundPayment(a);

        act.ShouldThrow<InvalidOperationException>();
        a.IsRefundPaid.ShouldBeTrue();
        a.RefundPaidAmount.ShouldBe(60m);
        booking.RefundedAmount.ShouldBe(100m);
    }

    [Fact]
    public void NotUndoARefundThatIsNotPaid()
    {
        var (booking, _, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, 40m)], CancelledAt, "Guest is ill");

        Action act = () => booking.UndoRefundPayment(b);

        act.ShouldThrow<InvalidOperationException>();
    }

    [Theory]
    [InlineData(8, true)]    // two days before
    [InlineData(9, true)]    // the day before, last chance
    [InlineData(10, false)]  // check-in day
    [InlineData(11, false)]  // already staying
    public void LetTheGuestCancelOnlyBeforeTheCheckInDay(int day, bool expected)
    {
        var (booking, a, _) = CreatePaidBookingWithTwoRooms();

        booking.CanGuestCancel(a, new DateOnly(2026, 10, day)).ShouldBe(expected);
    }

    [Fact]
    public void NotLetTheGuestCancelARoomThatIsAlreadyCancelled()
    {
        var (booking, a, b) = CreatePaidBookingWithTwoRooms();
        booking.CancelRooms([new RoomCancellation(b, 40m)], CancelledAt, "Guest is ill");

        booking.CanGuestCancel(b, new DateOnly(2026, 10, 8)).ShouldBeFalse();
        booking.CanGuestCancel(a, new DateOnly(2026, 10, 8)).ShouldBeTrue();
    }

    [Fact]
    public void NotLetTheGuestCancelASettledBooking()
    {
        var (booking, a, _) = CreatePaidBookingWithTwoRooms();
        booking.Settle(new DateTime(2026, 10, 2, 8, 0, 0, DateTimeKind.Utc));

        booking.CanGuestCancel(a, new DateOnly(2026, 10, 8)).ShouldBeFalse();
    }

    [Fact]
    public void NotAnswerForARoomOfAnotherBooking()
    {
        var (booking, _, _) = CreatePaidBookingWithTwoRooms();
        var (_, other, _) = CreatePaidBookingWithTwoRooms();

        Should.Throw<ArgumentException>(() => booking.CanGuestCancel(other, new DateOnly(2026, 10, 8)));
    }

    [Fact]
    public void StoreTrimmedSourceWhenProvided()
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2, source: "  Phone  ");

        booking.Source.ShouldBe("Phone");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void LeaveSourceNullWhenNotProvided(string? source)
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2, source: source);

        booking.Source.ShouldBeNull();
    }

    [Fact]
    public void RejectASourceLongerThanTheMaxLength()
    {
        Action act = () => new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2, source: new string('x', Booking.SourceMaxLength + 1));

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void DefaultPaymentOptionToStripe()
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);

        booking.PaymentOption.ShouldBe(BookingPaymentOption.Stripe);
    }

    [Theory]
    [InlineData(BookingPaymentOption.PayOnSite)]
    [InlineData(BookingPaymentOption.NoPaymentYet)]
    public void StoreSelectedPaymentOptionWhenProvided(BookingPaymentOption paymentOption)
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2, paymentOption: paymentOption);

        booking.PaymentOption.ShouldBe(paymentOption);
    }

    [Fact]
    public void RejectOutOfRangePaymentOption()
    {
        Action act = () => new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2, paymentOption: (BookingPaymentOption)99);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void ApplyPromotionCodeAndDeductFromAmountDue()
    {
        var roomType = new RoomType("Single Room", maxGuests: 1);
        var room = new Room("101", roomType);
        var rate = roomType.AddRate("Standard", 100m);
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 1);
        booking.AddRoom(room, rate);

        var promo = new PromotionCode("PROMO20", PromotionDiscountType.Percentage, 20m, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, PromotionAppliesTo.AllRates);

        booking.ActiveAmount.ShouldBe(200m);
        booking.AmountDue.ShouldBe(200m);

        booking.ApplyPromotionCode(promo, 40m);

        booking.PromotionCode.ShouldBe(promo);
        booking.AppliedPromotionCode.ShouldBe("PROMO20");
        booking.PromotionDiscount.ShouldBe(40m);
        booking.ActiveAmount.ShouldBe(200m);
        booking.AmountDue.ShouldBe(160m);
    }

    [Fact]
    public void CapAmountDueAtZeroWhenDiscountExceedsTotal()
    {
        var roomType = new RoomType("Single Room", maxGuests: 1);
        var room = new Room("101", roomType);
        var rate = roomType.AddRate("Standard", 50m);
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 1);
        booking.AddRoom(room, rate);

        var promo = new PromotionCode("BIGDISCOUNT", PromotionDiscountType.Fixed, 200m, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, PromotionAppliesTo.AllRates);

        booking.ApplyPromotionCode(promo, 150m);

        booking.AmountDue.ShouldBe(0m);
    }

    [Fact]
    public void RejectNegativeDiscountOnApplyPromotionCode()
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 1);
        var promo = new PromotionCode("PROMO", PromotionDiscountType.Fixed, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, PromotionAppliesTo.AllRates);

        Action act = () => booking.ApplyPromotionCode(promo, -10m);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void ExcludeDiscountOfCancelledRoomFromAmountDueOnPartialCancellation()
    {
        // 2 rooms at 100 EUR each, 1 night stay (e.g. Oct 10 to Oct 11)
        var roomType = new RoomType("Standard", maxGuests: 2);
        var rate = roomType.AddRate("Flexible", 100m);

        var booking = new Booking("20261006-0042", CreateGuest(), new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 11), 2);
        var roomA = booking.AddRoom(new Room("101", roomType), rate);
        var roomB = booking.AddRoom(new Room("102", roomType), rate);

        var promo = new PromotionCode("PROMO20", PromotionDiscountType.Percentage, 20m, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, PromotionAppliesTo.AllRates);
        booking.ApplyPromotionCode(promo, [(roomA, 20m), (roomB, 20m)]);

        booking.PromotionDiscount.ShouldBe(40m);
        booking.ActivePromotionDiscount.ShouldBe(40m);
        booking.ActiveAmount.ShouldBe(200m);
        booking.AmountDue.ShouldBe(160m);

        // Guest pays 160 EUR
        booking.AddPayment(160m).MarkAsPaid(DateTime.UtcNow);

        // Cancel roomA with 80 EUR refund (100% refund of what was paid for this room)
        booking.CancelRooms([new RoomCancellation(roomA, 80m)], DateTime.UtcNow, "Changed plans", adults: 1);

        // Only roomB is active now: TotalPrice = 100 EUR, Discount = 20 EUR
        booking.ActiveAmount.ShouldBe(100m);
        booking.ActivePromotionDiscount.ShouldBe(20m);
        booking.PromotionDiscount.ShouldBe(40m);
        booking.AmountDue.ShouldBe(80m); // NOT 60 EUR!
    }

    [Fact]
    public void AllowFreeCancellationWhenRefundsMatchDiscountedPaidAmount()
    {
        // 2 rooms at 100 EUR with a 20% code -> guest pays 160 EUR
        var roomType = new RoomType("Standard", maxGuests: 2);
        var rate = roomType.AddRate("Flexible", 100m);

        var booking = new Booking("20261006-0042", CreateGuest(), new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 11), 2);
        var roomA = booking.AddRoom(new Room("101", roomType), rate);
        var roomB = booking.AddRoom(new Room("102", roomType), rate);

        var promo = new PromotionCode("PROMO20", PromotionDiscountType.Percentage, 20m, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, PromotionAppliesTo.AllRates);
        booking.ApplyPromotionCode(promo, [(roomA, 20m), (roomB, 20m)]);

        booking.AddPayment(160m).MarkAsPaid(DateTime.UtcNow);

        // 100% refund on discounted price: 80 EUR for roomA, 80 EUR for roomB = 160 EUR total
        booking.CancelRooms([new RoomCancellation(roomA, 80m), new RoomCancellation(roomB, 80m)], DateTime.UtcNow, "Cancelled stay");

        booking.RefundedAmount.ShouldBe(160m);
        booking.IsCancelled.ShouldBeTrue();
    }

    [Fact]
    public void RejectRefundHigherThanDiscountedPriceOfRoom()
    {
        var roomType = new RoomType("Standard", maxGuests: 1);
        var rate = roomType.AddRate("Flexible", 100m);

        var booking = new Booking("20261006-0042", CreateGuest(), new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 11), 1);
        var room = booking.AddRoom(new Room("101", roomType), rate);

        var promo = new PromotionCode("PROMO20", PromotionDiscountType.Percentage, 20m, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, PromotionAppliesTo.AllRates);
        booking.ApplyPromotionCode(promo, [(room, 20m)]);

        booking.AddPayment(100m).MarkAsPaid(DateTime.UtcNow);

        // Attempting to refund 90 EUR for a room whose discounted price is 80 EUR should fail
        Action act = () => booking.CancelRooms([new RoomCancellation(room, 90m)], DateTime.UtcNow, "Too much refund");

        act.ShouldThrow<ArgumentException>()
            .Message.ShouldContain("The refund can't be more than the price of the room");
    }

    [Fact]
    public void StoreRemarks()
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);

        booking.SetRemarks("  Ground floor room preferred please  ");

        booking.Remarks.ShouldBe("Ground floor room preferred please");
    }

    [Fact]
    public void AllowNullRemarks()
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);

        booking.SetRemarks(null);

        booking.Remarks.ShouldBeNull();
    }

    [Fact]
    public void TreatWhitespaceRemarksAsNull()
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);

        booking.SetRemarks("    ");

        booking.Remarks.ShouldBeNull();
    }

    [Fact]
    public void NotAllowRemarksThatExceed500Characters()
    {
        var booking = new Booking("20261006-0042", CreateGuest(), CheckIn, CheckOut, 2);
        var tooLong = new string('x', 501);

        Action act = () => booking.SetRemarks(tooLong);

        act.ShouldThrow<ArgumentException>();
    }
}
