using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Bookings;
using Rise.Domain.ExtraServices;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Persistence.Triggers;
using Rise.Services.Billing;
using Rise.Services.Tests.Fakers;
using Rise.Shared.Billing;

namespace Rise.Services.Tests.Billing;

/// <summary>
/// tests for the extra services the admin adds to a booking, see <see cref="BillingService.AddExtraServiceAsync"/>
/// 1 booking of 2 nights for 2 guests in room 101 at 110 a night, VAT on in the settings,
/// breakfast 15 per person per night and wine tasting 45 per person once at 10 % VAT, an inactive spa,
/// an excursion of 100 once at 22 % VAT
/// </summary>
public class BillingServiceExtraServicesShould
{
    private sealed record Seed(ApplicationDbContext DbContext, BillingService Service, int BookingId,
        int BreakfastId, int WineId, int SpaId, int ExcursionId);

    private static async Task<Seed> SeedAsync(string databaseName, Action<Booking>? tweak = null)
    {
        var dbContext = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName)
            .UseTriggers(o => o.AddTrigger<EntityBeforeSaveTrigger>())
            .Options);
        dbContext.GeneralSettings.Add(new GeneralSettings(true, 10m));

        var room = new Room("101", new RoomType("Double Room"));
        var rate = room.RoomType.AddRate("Flexible", 100m);
        var guest = new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56",
            new GuestAddress("Koningstraat 12", null, "Belgium"));
        var booking = new Booking("20261001-SVM-000001", guest, new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 12), 2);
        booking.AddRoom(room, rate, 110m, vatPercentage: 10m);
        tweak?.Invoke(booking);

        var breakfast = new ExtraService("Breakfast", 15m, ChargeCadence.PerNight, isPerPerson: true, vatPercentage: 10m);
        var wine = new ExtraService("Wine tasting", 45m, ChargeCadence.Once, isPerPerson: true, vatPercentage: 10m);
        var spa = new ExtraService("Spa", 30m, ChargeCadence.Once, vatPercentage: 10m);
        spa.Deactivate();
        var excursion = new ExtraService("Excursion", 100m, ChargeCadence.Once, vatPercentage: 22m);

        dbContext.Rooms.Add(room);
        dbContext.Bookings.Add(booking);
        dbContext.ExtraServices.AddRange(breakfast, wine, spa, excursion);
        dbContext.AddItalianVatRates();
        await dbContext.SaveChangesAsync();
        // the service must load what it needs itself, tracked entities would hide a missing include
        dbContext.ChangeTracker.Clear();

        return new Seed(dbContext, new BillingService(dbContext), booking.Id, breakfast.Id, wine.Id, spa.Id, excursion.Id);
    }

    private static BillingRequest.AddExtraService Add(Seed seed, int extraServiceId, int quantity) => new()
    {
        BookingId = seed.BookingId,
        ExtraServiceId = extraServiceId,
        Quantity = quantity,
    };

    [Fact]
    public async Task UseTheVatOfTheExtraServiceItself()
    {
        var seed = await SeedAsync(nameof(UseTheVatOfTheExtraServiceItself));
        await using var _db = seed.DbContext;

        var result = await seed.Service.AddExtraServiceAsync(Add(seed, seed.ExcursionId, 1));

        result.IsSuccess.ShouldBeTrue();
        var line = await seed.DbContext.BillLines.SingleAsync();
        line.VatPercentage.ShouldBe(22m);
        line.UnitPrice.ShouldBe(122m);
    }

    [Fact]
    public async Task PutTheExtraServiceOnTheBillWithVat()
    {
        var seed = await SeedAsync(nameof(PutTheExtraServiceOnTheBillWithVat));
        await using var _db = seed.DbContext;

        var result = await seed.Service.AddExtraServiceAsync(Add(seed, seed.BreakfastId, 2));

        result.IsSuccess.ShouldBeTrue();
        // 2 nights x 2 guests = 4 breakfasts of 15 + 10 % VAT
        var line = result.Value.ExtraServices.ShouldHaveSingleItem();
        line.Description.ShouldBe("Breakfast · 2 nights × 2 guests");
        line.Quantity.ShouldBe(4);
        line.UnitPrice.ShouldBe(16.50m);
        line.VatPercentage.ShouldBe(10m);
        line.Total.ShouldBe(66m);
        result.Value.ExtraServicesTotal.ShouldBe(66m);
        result.Value.Total.ShouldBe(220m + 66m);
    }

    /// <summary>
    /// the free lines like minibar stay in their own list, the totals add both
    /// </summary>
    [Fact]
    public async Task KeepTheFreeLinesApartFromTheExtraServices()
    {
        var seed = await SeedAsync(nameof(KeepTheFreeLinesApartFromTheExtraServices));
        await using var _db = seed.DbContext;
        await seed.Service.AddLineAsync(new BillingRequest.AddLine
        {
            BookingId = seed.BookingId,
            Description = "Minibar",
            Quantity = 2,
            UnitPrice = 8m,
            VatPercentage = 22m,
        });
        seed.DbContext.ChangeTracker.Clear();

        var result = await seed.Service.AddExtraServiceAsync(Add(seed, seed.WineId, 1));

        result.IsSuccess.ShouldBeTrue();
        result.Value.ExtraServices.ShouldHaveSingleItem().Description.ShouldBe("Wine tasting · 1 guest");
        result.Value.OtherServices.ShouldHaveSingleItem().Description.ShouldBe("Minibar");
        result.Value.OtherServicesTotal.ShouldBe(16m);
        result.Value.ExtraServicesTotal.ShouldBe(49.50m);
        result.Value.Total.ShouldBe(220m + 16m + 49.50m);
    }

    /// <summary>
    /// the admin opens the bill again later and sees what was saved, a later price change in the catalogue doesn't change it
    /// </summary>
    [Fact]
    public async Task ShowTheSavedExtraServiceWhenTheBillIsOpenedAgain()
    {
        var seed = await SeedAsync(nameof(ShowTheSavedExtraServiceWhenTheBillIsOpenedAgain));
        await using var _db = seed.DbContext;
        await seed.Service.AddExtraServiceAsync(Add(seed, seed.BreakfastId, 1));
        var breakfast = await seed.DbContext.ExtraServices.SingleAsync(x => x.Id == seed.BreakfastId);
        breakfast.Price = 20m;
        await seed.DbContext.SaveChangesAsync();
        seed.DbContext.ChangeTracker.Clear();

        var bill = await seed.Service.GetBillAsync(seed.BookingId);

        var line = bill.Value.ExtraServices.ShouldHaveSingleItem();
        line.Description.ShouldBe("Breakfast · 1 night × 2 guests");
        line.UnitPrice.ShouldBe(16.50m);
        line.Total.ShouldBe(33m);
    }

    /// <summary>
    /// client decision 15/10: no breakfast on the arrival day, a stay of 2 nights has at most 2 breakfast days
    /// </summary>
    [Fact]
    public async Task RejectMoreNightsThanTheStay()
    {
        var seed = await SeedAsync(nameof(RejectMoreNightsThanTheStay));
        await using var _db = seed.DbContext;

        var result = await seed.Service.AddExtraServiceAsync(Add(seed, seed.BreakfastId, 3));

        result.Status.ShouldBe(ResultStatus.Invalid);
        var error = result.ValidationErrors.ShouldHaveSingleItem();
        error.Identifier.ShouldBe(nameof(BillingRequest.AddExtraService.Quantity));
        error.ErrorMessage.ShouldBe("Breakfast can be added at most 2 times for this stay.");
        (await seed.DbContext.BillLines.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task RejectMoreGuestsThanTheBooking()
    {
        var seed = await SeedAsync(nameof(RejectMoreGuestsThanTheBooking));
        await using var _db = seed.DbContext;

        var result = await seed.Service.AddExtraServiceAsync(Add(seed, seed.WineId, 3));

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldHaveSingleItem().ErrorMessage.ShouldContain("at most 2 times");
    }

    [Fact]
    public async Task RejectAnInactiveExtraService()
    {
        var seed = await SeedAsync(nameof(RejectAnInactiveExtraService));
        await using var _db = seed.DbContext;

        var result = await seed.Service.AddExtraServiceAsync(Add(seed, seed.SpaId, 1));

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldHaveSingleItem().Identifier.ShouldBe(nameof(BillingRequest.AddExtraService.ExtraServiceId));
    }

    /// <summary>
    /// same rule as the booking flow, an extra is on the bill once, the admin deletes it to change the quantity
    /// </summary>
    [Fact]
    public async Task RejectTheSameExtraServiceTwice()
    {
        var seed = await SeedAsync(nameof(RejectTheSameExtraServiceTwice));
        await using var _db = seed.DbContext;
        await seed.Service.AddExtraServiceAsync(Add(seed, seed.BreakfastId, 1));
        seed.DbContext.ChangeTracker.Clear();

        var result = await seed.Service.AddExtraServiceAsync(Add(seed, seed.BreakfastId, 1));

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldHaveSingleItem().ErrorMessage.ShouldContain("already on this bill");
    }

    [Fact]
    public async Task AllowTheExtraServiceAgainAfterItWasDeleted()
    {
        var seed = await SeedAsync(nameof(AllowTheExtraServiceAgainAfterItWasDeleted));
        await using var _db = seed.DbContext;
        var added = await seed.Service.AddExtraServiceAsync(Add(seed, seed.BreakfastId, 1));
        seed.DbContext.ChangeTracker.Clear();
        await seed.Service.DeleteLineAsync(new BillingRequest.DeleteLine
        {
            BookingId = seed.BookingId,
            LineId = added.Value.ExtraServices.Single().Id,
        });
        seed.DbContext.ChangeTracker.Clear();

        var result = await seed.Service.AddExtraServiceAsync(Add(seed, seed.BreakfastId, 2));

        result.IsSuccess.ShouldBeTrue();
        result.Value.ExtraServices.ShouldHaveSingleItem().Quantity.ShouldBe(4);
    }

    [Fact]
    public async Task RejectAnExtraServiceOnASettledBill()
    {
        var seed = await SeedAsync(nameof(RejectAnExtraServiceOnASettledBill), x => x.Settle(DateTime.UtcNow));
        await using var _db = seed.DbContext;

        var result = await seed.Service.AddExtraServiceAsync(Add(seed, seed.BreakfastId, 1));

        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task ReturnNotFoundForAnUnknownBooking()
    {
        var seed = await SeedAsync(nameof(ReturnNotFoundForAnUnknownBooking));
        await using var _db = seed.DbContext;

        var result = await seed.Service.AddExtraServiceAsync(new BillingRequest.AddExtraService
        {
            BookingId = 999,
            ExtraServiceId = seed.BreakfastId,
            Quantity = 1,
        });

        result.Status.ShouldBe(ResultStatus.NotFound);
    }
}
