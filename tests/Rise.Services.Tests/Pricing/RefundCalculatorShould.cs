using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Services.Pricing;

namespace Rise.Services.Tests.Pricing;

/// <summary>
/// tests for <see cref="RefundCalculator"/>, plain c# so no db needed
/// the rate uses the client rules, 100% up to 30 days, 50% up to 7 days
/// </summary>
public class RefundCalculatorShould
{
    private static readonly DateOnly CheckIn = new(2026, 10, 31);

    // a booked room with a copy of the policy of its rate
    private static BookingRoom CreateBookingRoom(
        CancellationPolicy policy = CancellationPolicy.Refundable,
        int fullRefundDays = 30,
        int partialRefundDays = 7,
        int partialRefundPercent = 50)
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));
        var rate = room.RoomType.AddRate("Flexible", 79m);
        if (policy is CancellationPolicy.Refundable)
            rate.MakeRefundable(new RefundPolicy("Flexible", fullRefundDays, partialRefundDays, partialRefundPercent));

        var guest = new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium"));
        var booking = new Booking("20261006-0042", guest, CheckIn, CheckIn.AddDays(2), 2);

        return booking.AddRoom(room, rate);
    }

    /// <summary>
    /// the pct depends on the nb of days before arrival
    /// the limits 30 and 7 still give the bigger refund, the guest can cancel until midnight of that day
    /// </summary>
    [Theory]
    [InlineData(60, 100)]
    [InlineData(30, 100)]
    [InlineData(29, 50)]
    [InlineData(7, 50)]
    [InlineData(6, 0)]
    [InlineData(0, 0)]
    public void GiveThePctOfTheRuleThatMatches(int daysBeforeArrival, int expected)
    {
        var cancelledOn = CheckIn.AddDays(-daysBeforeArrival);

        RefundCalculator.RefundPercent(CreateBookingRoom(), CheckIn, cancelledOn).ShouldBe(expected);
    }

    /// <summary>
    /// works across months, 25 sep to 31 oct is 36 days
    /// </summary>
    [Fact]
    public void CountTheDaysAcrossMonths()
    {
        var cancelledOn = new DateOnly(2026, 9, 25);

        RefundCalculator.RefundPercent(CreateBookingRoom(), CheckIn, cancelledOn).ShouldBe(100);
    }

    /// <summary>
    /// ! a non refundable rate gives nothing back, even a long time before arrival
    /// </summary>
    [Fact]
    public void GiveNothingForANonRefundableRate()
    {
        var cancelledOn = CheckIn.AddDays(-100);

        RefundCalculator.RefundPercent(CreateBookingRoom(CancellationPolicy.NonRefundable), CheckIn, cancelledOn).ShouldBe(0);
    }

    /// <summary>
    /// 79 a night for 2 nights is 158, the amount follows the pct of each step
    /// </summary>
    [Theory]
    [InlineData(30, 158)]
    [InlineData(7, 79)]
    [InlineData(6, 0)]
    public void GiveTheAmountOfTheRuleThatMatches(int daysBeforeArrival, decimal expected)
    {
        var cancelledOn = CheckIn.AddDays(-daysBeforeArrival);

        RefundCalculator.RefundAmount(CreateBookingRoom(), CheckIn, 2, cancelledOn).ShouldBe(expected);
    }

    /// <summary>
    /// a guest who cancels on the arrival day or after it gets nothing back, even with a 0 day partial rule
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void GiveNothingWhenCancelledAfterTheArrival(int daysAfterArrival)
    {
        var bookingRoom = CreateBookingRoom(fullRefundDays: 30, partialRefundDays: 0, partialRefundPercent: 50);
        var cancelledOn = CheckIn.AddDays(daysAfterArrival);

        RefundCalculator.RefundPercent(bookingRoom, CheckIn, cancelledOn).ShouldBe(0);
    }

    /// <summary>
    /// the admin can change the days and the pct, eg 100 up to 14 days and 25 up to 3 days
    /// </summary>
    [Theory]
    [InlineData(14, 100)]
    [InlineData(13, 25)]
    [InlineData(3, 25)]
    [InlineData(2, 0)]
    public void FollowTheDaysAndPctChosenByTheAdmin(int daysBeforeArrival, int expected)
    {
        var bookingRoom = CreateBookingRoom(fullRefundDays: 14, partialRefundDays: 3, partialRefundPercent: 25);
        var cancelledOn = CheckIn.AddDays(-daysBeforeArrival);

        RefundCalculator.RefundPercent(bookingRoom, CheckIn, cancelledOn).ShouldBe(expected);
    }

    /// <summary>
    /// a partial rule of 0 pct gives nothing between the two limits, the full refund still works before
    /// </summary>
    [Theory]
    [InlineData(30, 100)]
    [InlineData(10, 0)]
    public void GiveNothingBetweenTheLimitsWithAPartialRuleOfZeroPct(int daysBeforeArrival, int expected)
    {
        var bookingRoom = CreateBookingRoom(fullRefundDays: 30, partialRefundDays: 7, partialRefundPercent: 0);
        var cancelledOn = CheckIn.AddDays(-daysBeforeArrival);

        RefundCalculator.RefundPercent(bookingRoom, CheckIn, cancelledOn).ShouldBe(expected);
    }

    /// <summary>
    /// ! the booked room keeps the policy of the day it was booked, a later change on the rate gives the same refund
    /// </summary>
    [Fact]
    public void KeepThePolicyOfTheBookingDayWhenTheRateChangesLater()
    {
        var bookingRoom = CreateBookingRoom(fullRefundDays: 30, partialRefundDays: 7, partialRefundPercent: 50);

        bookingRoom.Rate.RefundPolicy!.Update("Flexible", 60, 7, 50);
        bookingRoom.Rate.MakeNonRefundable();

        RefundCalculator.RefundPercent(bookingRoom, CheckIn, CheckIn.AddDays(-30)).ShouldBe(100);
    }

    /// <summary>
    /// a step without refund has no deadline, and the day before check-in is the last day a guest can cancel
    /// </summary>
    [Theory]
    [InlineData(30, 7, 50, "30:100 7:50")]
    [InlineData(30, 7, 0, "30:100")]
    [InlineData(30, 0, 50, "30:100 1:50")]
    [InlineData(1, 0, 50, "1:100")]
    public void ListTheDeadlineOfEveryRefundStep(int fullRefundDays, int partialRefundDays, int partialRefundPercent, string expected)
    {
        var bookingRoom = CreateBookingRoom(CancellationPolicy.Refundable, fullRefundDays, partialRefundDays, partialRefundPercent);

        var deadlines = RefundCalculator.Deadlines(bookingRoom, CheckIn);

        string.Join(' ', deadlines.Select(x => $"{CheckIn.DayNumber - x.Until.DayNumber}:{x.Percent}")).ShouldBe(expected);
    }

    [Fact]
    public void ListNoDeadlineForANonRefundableRate()
        => RefundCalculator.Deadlines(CreateBookingRoom(CancellationPolicy.NonRefundable), CheckIn).ShouldBeEmpty();

    [Fact]
    public void GiveNoAmountForANonRefundableRate()
    {
        var cancelledOn = CheckIn.AddDays(-100);

        RefundCalculator.RefundAmount(CreateBookingRoom(CancellationPolicy.NonRefundable), CheckIn, 2, cancelledOn).ShouldBe(0m);
    }

    /// <summary>
    /// 33.33 a night at 50 pct for 1 night gives 16.665, the refund is rounded to cents
    /// </summary>
    /// <summary>
    /// 50 % of 33.33 is 16.665, half a cent goes up like the prices and VAT
    /// </summary>
    [Fact]
    public void RoundTheAmountToCents()
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));
        var guest = new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium"));
        var booking = new Booking("20261006-0042", guest, CheckIn, CheckIn.AddDays(1), 1);
        var rate = room.RoomType.AddRate("Flexible", 33.33m);
        rate.MakeRefundable(new RefundPolicy("Flexible", 30, 7, 50));
        var bookingRoom = booking.AddRoom(room, rate);

        RefundCalculator.RefundAmount(bookingRoom, CheckIn, 1, CheckIn.AddDays(-7)).ShouldBe(16.67m);
    }

    [Fact]
    public void CalculateRefundBasedOnDiscountedPrice()
    {
        var bookingRoom = CreateBookingRoom();
        // 2 nights * 79 = 158. Apply 38 discount via promotion code so the guest paid 120.
        var promo = new Rise.Domain.Promotions.PromotionCode("PROMO", Rise.Domain.Promotions.PromotionDiscountType.Fixed, 38m, CheckIn.AddDays(-60), CheckIn.AddDays(60), null, Rise.Domain.Promotions.PromotionAppliesTo.AllRates);
        bookingRoom.Booking.ApplyPromotionCode(promo, 38m);

        var cancelledOn = CheckIn.AddDays(-30); // 100% refund
        RefundCalculator.RefundAmount(bookingRoom, CheckIn, 2, cancelledOn).ShouldBe(120m);

        var partialCancelledOn = CheckIn.AddDays(-7); // 50% refund
        RefundCalculator.RefundAmount(bookingRoom, CheckIn, 2, partialCancelledOn).ShouldBe(60m);
    }
}
