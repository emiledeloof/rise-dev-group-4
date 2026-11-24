using Rise.Domain.ExtraServices;
using Rise.Domain.Rooms;

namespace Rise.Domain.Tests.Rates;

public class RateShould
{
    [Fact]
    public void BelongToItsRoomTypeAndKeepItsPricingDetails()
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));

        var rate = room.RoomType.AddRate(
            "  Standard  ",
            79m,
            "Flexible cancellation",
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31));

        rate.RoomType.ShouldBe(room.RoomType);
        rate.Name.ShouldBe("Standard");
        rate.PricePerNight.ShouldBe(79m);
        rate.IsActive.ShouldBeTrue();
        rate.Description.ShouldBe("Flexible cancellation");
        rate.StartDate.ShouldBe(new DateOnly(2026, 10, 1));
        rate.EndDate.ShouldBe(new DateOnly(2026, 10, 31));
        room.RoomType.Rates.ShouldContain(rate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectAnEmptyName(string? name)
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));

        Action act = () => room.RoomType.AddRate(name!, 79m);

        act.ShouldThrow<ArgumentException>();
        room.RoomType.Rates.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RejectANonPositivePrice(decimal price)
    {
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));

        Action act = () => room.RoomType.AddRate("Standard", price);

        act.ShouldThrow<ArgumentException>();
        room.RoomType.Rates.ShouldBeEmpty();
    }

    /// <summary>
    /// a new rate uses the client rules, 100% up to 30 days, 50% up to 7 days
    /// </summary>
    [Fact]
    public void BeRefundableByDefault()
    {
        var rate = new RoomType("Single Room", maxGuests: 1).AddRate("Standard", 79m);

        rate.CancellationPolicy.ShouldBe(CancellationPolicy.Refundable);
        rate.FullRefundDays.ShouldBe(30);
        rate.PartialRefundDays.ShouldBe(7);
        rate.PartialRefundPercent.ShouldBe(50);
    }

    /// <summary>
    /// a negative nb of days is refused by the Guard
    /// </summary>
    [Fact]
    public void RejectNegativeRefundDays()
    {
        var rate = new RoomType("Single Room", maxGuests: 1).AddRate("Standard", 79m);

        Should.Throw<ArgumentException>(() => rate.FullRefundDays = -1);
        Should.Throw<ArgumentException>(() => rate.PartialRefundDays = -1);
    }

    /// <summary>
    /// a pct outside 0 to 100 is refused by the Guard
    /// </summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void RejectAPartialRefundOutsideZeroToHundred(int percent)
    {
        var rate = new RoomType("Single Room", maxGuests: 1).AddRate("Standard", 79m);

        Should.Throw<ArgumentOutOfRangeException>(() => rate.PartialRefundPercent = percent);
    }

    [Fact]
    public void HaveEmptyIncludedServicesByDefault()
    {
        var rate = new RoomType("Single Room", maxGuests: 1).AddRate("Standard", 79m);

        rate.IncludedServices.ShouldBeEmpty();
    }

    [Fact]
    public void AddIncludedServicesAndPreventDuplicates()
    {
        var rate = new RoomType("Single Room", maxGuests: 1).AddRate("Package", 120m);
        var breakfast = new ExtraService("Breakfast", 15m, ChargeCadence.PerNight, isPerPerson: true);
        var parking = new ExtraService("Parking", 10m, ChargeCadence.PerNight, isPerPerson: false);

        rate.AddIncludedService(breakfast);
        rate.AddIncludedService(parking);
        rate.AddIncludedService(breakfast); // duplicate check

        rate.IncludedServices.Count.ShouldBe(2);
        rate.IncludedServices.ShouldContain(breakfast);
        rate.IncludedServices.ShouldContain(parking);
    }

    [Fact]
    public void RemoveIncludedService()
    {
        var rate = new RoomType("Single Room", maxGuests: 1).AddRate("Package", 120m);
        var breakfast = new ExtraService("Breakfast", 15m, ChargeCadence.PerNight, isPerPerson: true);
        var parking = new ExtraService("Parking", 10m, ChargeCadence.PerNight, isPerPerson: false);

        rate.AddIncludedService(breakfast);
        rate.AddIncludedService(parking);
        rate.RemoveIncludedService(breakfast);

        rate.IncludedServices.Count.ShouldBe(1);
        rate.IncludedServices.ShouldNotContain(breakfast);
        rate.IncludedServices.ShouldContain(parking);
    }

    [Fact]
    public void SetIncludedServicesReplacesExisting()
    {
        var rate = new RoomType("Single Room", maxGuests: 1).AddRate("Package", 120m);
        var breakfast = new ExtraService("Breakfast", 15m, ChargeCadence.PerNight, isPerPerson: true);
        var spa = new ExtraService("Spa Access", 25m, ChargeCadence.Once, isPerPerson: true);
        var parking = new ExtraService("Parking", 10m, ChargeCadence.PerNight, isPerPerson: false);

        rate.AddIncludedService(breakfast);
        rate.SetIncludedServices([spa, parking]);

        rate.IncludedServices.Count.ShouldBe(2);
        rate.IncludedServices.ShouldNotContain(breakfast);
        rate.IncludedServices.ShouldContain(spa);
        rate.IncludedServices.ShouldContain(parking);
    }

    /// <summary>
    /// ! a rate that ends before it starts can never be booked, only the form refuses it today, not the entity
    /// </summary>
    [Fact(Skip = "known gap, Rate accepts an end date before the start date, remove Skip once the entity guards it")]
    public void RejectAnEndDateBeforeTheStartDate()
    {
        var roomType = new RoomType("Single Room", maxGuests: 1);

        Should.Throw<ArgumentException>(() => roomType.AddRate(
            "Standard",
            79m,
            validFrom: new DateOnly(2026, 10, 31),
            validTo: new DateOnly(2026, 10, 1)));
    }

    /// <summary>
    /// ! the 50 pct period cannot start before the 100 pct one, only the form refuses it today, not the entity
    /// eg 100 pct up to 30 days and 50 pct up to 40 days makes no sense for the guest
    /// </summary>
    [Fact(Skip = "known gap, Rate accepts a partial refund period longer than the full one, remove Skip once the entity guards it")]
    public void RejectAPartialRefundPeriodLongerThanTheFullOne()
    {
        var rate = new RoomType("Single Room", maxGuests: 1).AddRate("Standard", 79m);
        rate.FullRefundDays = 30;

        Should.Throw<ArgumentException>(() => rate.PartialRefundDays = 40);
    }
}
