using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.ExtraServices;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Services.Rates;
using Rise.Shared.Rates;

namespace Rise.Services.Tests.Rates;

public class RateServiceCreateShould
{
    [Fact]
    public async Task CreateRateForAnExistingRoom()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(nameof(CreateRateForAnExistingRoom))
            .Options;
        await using var dbContext = new ApplicationDbContext(options);
        var room = new Room("101", new RoomType("Single Room", maxGuests: 1));
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();

        var result = await new RateService(dbContext).CreateAsync(new RateRequest.Create
        {
            Name = "Standard",
            PricePerNight = 79m,
            IsActive = false,
            Description = "Flexible cancellation",
            RoomName = "Single Room",
            StartDate = new DateOnly(2026, 10, 1),
            EndDate = new DateOnly(2026, 10, 31),
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe("Standard");
        result.Value.RoomName.ShouldBe("Single Room");
        result.Value.PricePerNight.ShouldBe(79m);
        result.Value.IsActive.ShouldBeFalse();
        result.Value.Description.ShouldBe("Flexible cancellation");
        result.Value.StartDate.ShouldBe(new DateOnly(2026, 10, 1));
        result.Value.EndDate.ShouldBe(new DateOnly(2026, 10, 31));

        var savedRate = await dbContext.Rates.SingleAsync();
        savedRate.RoomType.Id.ShouldBe(room.RoomType.Id);
        savedRate.StartDate.ShouldBe(new DateOnly(2026, 10, 1));
        savedRate.EndDate.ShouldBe(new DateOnly(2026, 10, 31));
        savedRate.IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task ReturnNotFoundWhenCreatingRateForAnUnknownRoom()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(nameof(ReturnNotFoundWhenCreatingRateForAnUnknownRoom))
            .Options;
        await using var dbContext = new ApplicationDbContext(options);

        var result = await new RateService(dbContext).CreateAsync(new RateRequest.Create
        {
            Name = "Standard",
            PricePerNight = 79m,
            RoomName = "Missing Room",
        });

        result.Status.ShouldBe(ResultStatus.NotFound);
        (await dbContext.Rates.CountAsync()).ShouldBe(0);
    }

    // empty db with 1 room, each test gives its own db name
    private static async Task<ApplicationDbContext> CreateDbWithARoomAsync(string databaseName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;
        var dbContext = new ApplicationDbContext(options);
        dbContext.Rooms.Add(new Room("101", new RoomType("Single Room", maxGuests: 1)));
        await dbContext.SaveChangesAsync();
        return dbContext;
    }

    /// <summary>
    /// ! without the box checked the new rate is non refundable, even if the domain default is refundable
    /// </summary>
    [Fact]
    public async Task CreateANonRefundableRateByDefault()
    {
        await using var dbContext = await CreateDbWithARoomAsync(nameof(CreateANonRefundableRateByDefault));

        await new RateService(dbContext).CreateAsync(new RateRequest.Create
        {
            Name = "Standard",
            PricePerNight = 79m,
            RoomName = "Single Room",
            MinNights = 2,
        });

        var saved = await dbContext.Rates.SingleAsync();
        saved.CancellationPolicy.ShouldBe(CancellationPolicy.NonRefundable);
        saved.MinNights.ShouldBe(2);
    }

    /// <summary>
    /// a refundable rate follows the policy picked in the form
    /// </summary>
    [Fact]
    public async Task CreateARefundableRateWithThePickedPolicy()
    {
        await using var dbContext = await CreateDbWithARoomAsync(nameof(CreateARefundableRateWithThePickedPolicy));
        var policy = new RefundPolicy("Strict", 45, 10, 30);
        dbContext.RefundPolicies.Add(policy);
        await dbContext.SaveChangesAsync();

        var result = await new RateService(dbContext).CreateAsync(new RateRequest.Create
        {
            Name = "Flexible",
            PricePerNight = 99m,
            RoomName = "Single Room",
            IsRefundable = true,
            RefundPolicyId = policy.Id,
        });

        result.IsSuccess.ShouldBeTrue();
        var saved = await dbContext.Rates.Include(r => r.RefundPolicy).SingleAsync();
        saved.CancellationPolicy.ShouldBe(CancellationPolicy.Refundable);
        saved.RefundPolicy.ShouldBe(policy);
    }

    [Fact]
    public async Task NotCreateARefundableRateWithADeletedPolicy()
    {
        await using var dbContext = await CreateDbWithARoomAsync(nameof(NotCreateARefundableRateWithADeletedPolicy));
        var policy = new RefundPolicy("Old", 30, 7, 50) { IsDeleted = true };
        dbContext.RefundPolicies.Add(policy);
        await dbContext.SaveChangesAsync();

        var result = await new RateService(dbContext).CreateAsync(new RateRequest.Create
        {
            Name = "Flexible",
            PricePerNight = 99m,
            RoomName = "Single Room",
            IsRefundable = true,
            RefundPolicyId = policy.Id,
        });

        result.Status.ShouldBe(ResultStatus.NotFound);
        (await dbContext.Rates.AnyAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task CreateRateWithIncludedExtraServices()
    {
        await using var dbContext = await CreateDbWithARoomAsync(nameof(CreateRateWithIncludedExtraServices));
        var breakfast = new ExtraService("Breakfast", 15m, ChargeCadence.PerNight, isPerPerson: true);
        var parking = new ExtraService("Parking", 10m, ChargeCadence.PerNight, isPerPerson: false);
        dbContext.ExtraServices.AddRange(breakfast, parking);
        await dbContext.SaveChangesAsync();

        var result = await new RateService(dbContext).CreateAsync(new RateRequest.Create
        {
            Name = "Bed & Breakfast",
            PricePerNight = 110m,
            RoomName = "Single Room",
            IncludedServiceIds = [breakfast.Id, parking.Id],
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.IncludedServices.Count().ShouldBe(2);

        var savedRate = await dbContext.Rates.Include(r => r.IncludedServices).SingleAsync();
        savedRate.IncludedServices.Count.ShouldBe(2);
        savedRate.IncludedServices.ShouldContain(s => s.Name == "Breakfast");
        savedRate.IncludedServices.ShouldContain(s => s.Name == "Parking");
    }
}
