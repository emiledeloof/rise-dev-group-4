using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Bookings;
using Rise.Domain.ExtraServices;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Persistence.Triggers;
using Rise.Services.Tests.Fakers;
using Rise.Services.VatRates;
using Rise.Shared.VatRates;

namespace Rise.Services.Tests.VatRates;

/// <summary>
/// tests for <see cref="VatRateService"/>, the VAT rates of the admin settings page
/// an in memory db with the Italian rates, VAT on at 22 % for the rooms, breakfast at 10 % and an excursion at 22 %
/// </summary>
public class VatRateServiceShould
{
    private static async Task<ApplicationDbContext> SeedAsync(string databaseName)
    {
        var dbContext = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName)
            .UseTriggers(o => o.AddTrigger<EntityBeforeSaveTrigger>())
            .Options);

        dbContext.AddItalianVatRates();
        dbContext.GeneralSettings.Add(new GeneralSettings(true, 22m));
        dbContext.ExtraServices.AddRange(
            new ExtraService("Breakfast", 15m, ChargeCadence.PerNight, isPerPerson: true, vatPercentage: 10m),
            new ExtraService("Excursion", 100m, ChargeCadence.Once, vatPercentage: 22m));
        await dbContext.SaveChangesAsync();
        return dbContext;
    }

    private static Task<VatRate> RateAsync(ApplicationDbContext dbContext, decimal percentage)
        => dbContext.VatRates.SingleAsync(x => !x.IsDeleted && x.Percentage == percentage);

    [Fact]
    public async Task ListTheRatesHighestFirst()
    {
        await using var dbContext = await SeedAsync(nameof(ListTheRatesHighestFirst));

        var result = await new VatRateService(dbContext).GetIndexAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.VatRates.Select(x => x.Percentage).ShouldBe([22m, 10m, 5m, 4m, 0m]);
        result.Value.VatRates[0].Name.ShouldBe("Aliquota ordinaria");
    }

    [Fact]
    public async Task NotListADeletedRate()
    {
        await using var dbContext = await SeedAsync(nameof(NotListADeletedRate));
        dbContext.VatRates.Remove(await RateAsync(dbContext, 4m));
        await dbContext.SaveChangesAsync();

        var result = await new VatRateService(dbContext).GetIndexAsync();

        result.Value.VatRates.Select(x => x.Percentage).ShouldNotContain(4m);
    }

    [Fact]
    public async Task CreateARate()
    {
        await using var dbContext = await SeedAsync(nameof(CreateARate));

        var result = await new VatRateService(dbContext).CreateAsync(new VatRateRequest.Create { Name = "Special", Percentage = 7.5m });

        result.IsSuccess.ShouldBeTrue();
        var saved = await dbContext.VatRates.SingleAsync(x => x.Id == result.Value.Id);
        saved.Name.ShouldBe("Special");
        saved.Percentage.ShouldBe(7.5m);
    }

    [Fact]
    public async Task RefuseADuplicatePercentage()
    {
        await using var dbContext = await SeedAsync(nameof(RefuseADuplicatePercentage));

        var result = await new VatRateService(dbContext).CreateAsync(new VatRateRequest.Create { Name = "Again", Percentage = 22m });

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await dbContext.VatRates.CountAsync()).ShouldBe(5);
    }

    [Fact]
    public async Task AllowThePercentageOfADeletedRateAgain()
    {
        await using var dbContext = await SeedAsync(nameof(AllowThePercentageOfADeletedRateAgain));
        dbContext.VatRates.Remove(await RateAsync(dbContext, 4m));
        await dbContext.SaveChangesAsync();

        var result = await new VatRateService(dbContext).CreateAsync(new VatRateRequest.Create { Name = "Minima", Percentage = 4m });

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task MoveTheSettingsAndExtrasToTheNewPercentageButNotTheBills()
    {
        await using var dbContext = await SeedAsync(nameof(MoveTheSettingsAndExtrasToTheNewPercentageButNotTheBills));
        var guest = new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium"));
        var room = new Room("101", new RoomType("Double Room"));
        var booking = new Booking("20261001-SVM-000001", guest, new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 12), 2);
        booking.AddRoom(room, room.RoomType.AddRate("Flexible", 100m), 122m, vatPercentage: 22m);
        booking.AddBillLine("Minibar", 2, 8m, 22m);
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync();
        var standard = await RateAsync(dbContext, 22m);

        var result = await new VatRateService(dbContext).EditAsync(new VatRateRequest.Edit
        {
            VatRateId = standard.Id,
            Name = "Aliquota ordinaria",
            Percentage = 23m,
        });

        result.IsSuccess.ShouldBeTrue();
        (await dbContext.GeneralSettings.SingleAsync()).VatPercentage.ShouldBe(23m);
        (await dbContext.ExtraServices.SingleAsync(x => x.Name == "Excursion")).VatPercentage.ShouldBe(23m);
        (await dbContext.ExtraServices.SingleAsync(x => x.Name == "Breakfast")).VatPercentage.ShouldBe(10m);
        (await dbContext.BillLines.SingleAsync()).VatPercentage.ShouldBe(22m);
        (await dbContext.Set<BookingRoom>().SingleAsync()).VatPercentage.ShouldBe(22m);
    }

    [Fact]
    public async Task RenameARateWithoutChangingItsPercentage()
    {
        await using var dbContext = await SeedAsync(nameof(RenameARateWithoutChangingItsPercentage));
        var reduced = await RateAsync(dbContext, 10m);

        var result = await new VatRateService(dbContext).EditAsync(new VatRateRequest.Edit
        {
            VatRateId = reduced.Id,
            Name = "Ridotta",
            Percentage = 10m,
        });

        result.IsSuccess.ShouldBeTrue();
        (await RateAsync(dbContext, 10m)).Name.ShouldBe("Ridotta");
    }

    [Fact]
    public async Task RefuseToEditIntoAnExistingPercentage()
    {
        await using var dbContext = await SeedAsync(nameof(RefuseToEditIntoAnExistingPercentage));
        var reduced = await RateAsync(dbContext, 10m);

        var result = await new VatRateService(dbContext).EditAsync(new VatRateRequest.Edit
        {
            VatRateId = reduced.Id,
            Name = "Ridotta",
            Percentage = 22m,
        });

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await dbContext.ExtraServices.SingleAsync(x => x.Name == "Breakfast")).VatPercentage.ShouldBe(10m);
    }

    [Fact]
    public async Task ReturnNotFoundWhenEditingAnUnknownRate()
    {
        await using var dbContext = await SeedAsync(nameof(ReturnNotFoundWhenEditingAnUnknownRate));

        var result = await new VatRateService(dbContext).EditAsync(new VatRateRequest.Edit { VatRateId = 999, Name = "X", Percentage = 1m });

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task DeleteAnUnusedRateSoftly()
    {
        await using var dbContext = await SeedAsync(nameof(DeleteAnUnusedRateSoftly));
        var minima = await RateAsync(dbContext, 4m);

        var result = await new VatRateService(dbContext).DeleteAsync(minima.Id);

        result.IsSuccess.ShouldBeTrue();
        (await dbContext.VatRates.SingleAsync(x => x.Id == minima.Id)).IsDeleted.ShouldBeTrue();
    }

    [Fact]
    public async Task RefuseToDeleteTheRateOfTheRooms()
    {
        await using var dbContext = await SeedAsync(nameof(RefuseToDeleteTheRateOfTheRooms));
        var standard = await RateAsync(dbContext, 22m);

        var result = await new VatRateService(dbContext).DeleteAsync(standard.Id);

        result.Status.ShouldBe(ResultStatus.Conflict);
        var message = result.Errors.ShouldHaveSingleItem();
        message.ShouldContain("general VAT setting");
        message.ShouldContain("Excursion");
        (await RateAsync(dbContext, 22m)).IsDeleted.ShouldBeFalse();
    }

    [Fact]
    public async Task RefuseToDeleteARateAnExtraServiceUses()
    {
        await using var dbContext = await SeedAsync(nameof(RefuseToDeleteARateAnExtraServiceUses));
        var reduced = await RateAsync(dbContext, 10m);

        var result = await new VatRateService(dbContext).DeleteAsync(reduced.Id);

        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.ShouldHaveSingleItem().ShouldContain("Breakfast");
    }

    [Fact]
    public async Task DeleteARateOnlyADeletedExtraServiceUsed()
    {
        await using var dbContext = await SeedAsync(nameof(DeleteARateOnlyADeletedExtraServiceUsed));
        dbContext.ExtraServices.Remove(await dbContext.ExtraServices.SingleAsync(x => x.Name == "Breakfast"));
        await dbContext.SaveChangesAsync();
        var reduced = await RateAsync(dbContext, 10m);

        var result = await new VatRateService(dbContext).DeleteAsync(reduced.Id);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task ReturnNotFoundWhenDeletingAnUnknownRate()
    {
        await using var dbContext = await SeedAsync(nameof(ReturnNotFoundWhenDeletingAnUnknownRate));

        var result = await new VatRateService(dbContext).DeleteAsync(999);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }
}
