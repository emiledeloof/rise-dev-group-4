using Microsoft.EntityFrameworkCore;
using Rise.Domain.ExtraServices;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Services.Rates;
using Rise.Shared.Rates;

namespace Rise.Services.Tests.Rates;

public class RateServiceIndexShould
{
    private const string DoubleRoom = "Double Room";
    private const string SingleRoom = "Single Room";

    private static async Task<ApplicationDbContext> CreateSeededDbContextAsync(string databaseName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;
        var dbContext = new ApplicationDbContext(options);

        var doubleRoom = new Room("101", new RoomType(DoubleRoom));
        var flexiblePolicy = new RefundPolicy("Flexible", 30, 7, 50);
        doubleRoom.RoomType.AddRate("Flexible", 120m, "Flexible cancellation").MakeRefundable(flexiblePolicy);
        // * new rates are non refundable by default
        var nonRefundable = doubleRoom.RoomType.AddRate("Non-refundable", 90m, "No refund");
        nonRefundable.MinNights = 2;
        nonRefundable.IsActive = false;
        doubleRoom.RoomType.AddRate("Deleted rate", 70m, "Archived policy").IsDeleted = true;

        var singleRoom = new Room("102", new RoomType(SingleRoom, maxGuests: 1));
        singleRoom.RoomType.AddRate("Standard", 75m).MakeRefundable(flexiblePolicy);

        // the rates belong to the type, so the type is the one that is deleted
        var deletedRoom = new Room("103", new RoomType("Deleted Room") { IsDeleted = true }) { IsDeleted = true };
        deletedRoom.RoomType.AddRate("Archived", 50m, "Deleted room policy");

        dbContext.Rooms.AddRange(doubleRoom, singleRoom, deletedRoom);
        await dbContext.SaveChangesAsync();

        return dbContext;
    }

    [Fact]
    public async Task FilterRatesByRoomName()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(FilterRatesByRoomName));

        var result = await new RateService(dbContext).GetIndexAsync(new RateRequest.Index
        {
            RoomName = DoubleRoom,
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.TotalCount.ShouldBe(2);
        result.Value.Rates.Select(rate => rate.RoomName).Distinct().ShouldBe([DoubleRoom]);
    }

    [Fact]
    public async Task FilterByDateRangeAndKeepOverlappingRatesForTheSameRoom()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(nameof(FilterByDateRangeAndKeepOverlappingRatesForTheSameRoom))
            .Options;
        await using var dbContext = new ApplicationDbContext(options);

        var room = new Room("101", new RoomType(DoubleRoom));
        room.RoomType.AddRate("Autumn", 120m, validFrom: new DateOnly(2026, 10, 1), validTo: new DateOnly(2026, 10, 31));
        room.RoomType.AddRate("Autumn special", 100m, validFrom: new DateOnly(2026, 10, 1), validTo: new DateOnly(2026, 10, 31));
        room.RoomType.AddRate("Any dates", 90m);
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();

        var result = await new RateService(dbContext).GetIndexAsync(new RateRequest.Index
        {
            StartDate = new DateOnly(2026, 10, 1),
            EndDate = new DateOnly(2026, 10, 31),
            FilterByDateRange = true,
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.TotalCount.ShouldBe(2);
        result.Value.Rates.Select(rate => rate.Name).OrderBy(name => name)
            .ShouldBe(["Autumn", "Autumn special"]);
        result.Value.DateRanges.ShouldContain("2026-10-01 - 2026-10-31");
    }

    [Fact]
    public async Task FilterDateRangesWithAnOpenEndExactly()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(nameof(FilterDateRangesWithAnOpenEndExactly))
            .Options;
        await using var dbContext = new ApplicationDbContext(options);

        var room = new Room("101", new RoomType(DoubleRoom));
        room.RoomType.AddRate("Until October", 120m, validTo: new DateOnly(2026, 10, 31));
        room.RoomType.AddRate("From October", 100m, validFrom: new DateOnly(2026, 10, 1));
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();

        var result = await new RateService(dbContext).GetIndexAsync(new RateRequest.Index
        {
            EndDate = new DateOnly(2026, 10, 31),
            FilterByDateRange = true,
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Rates.Select(rate => rate.Name).ShouldBe(["Until October"]);
    }

    /// <summary>
    /// the policy filter uses the real cancellation policy, not the description
    /// </summary>
    [Fact]
    public async Task FilterRatesByCancellationPolicy()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(FilterRatesByCancellationPolicy));

        var result = await new RateService(dbContext).GetIndexAsync(new RateRequest.Index
        {
            Policy = RatePolicies.NonRefundable,
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.TotalCount.ShouldBe(1);
        result.Value.Rates.Single().Name.ShouldBe("Non-refundable");
    }

    [Fact]
    public async Task ApplyRoomAndPolicyFiltersTogether()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ApplyRoomAndPolicyFiltersTogether));

        var result = await new RateService(dbContext).GetIndexAsync(new RateRequest.Index
        {
            RoomName = DoubleRoom,
            Policy = RatePolicies.NonRefundable,
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.TotalCount.ShouldBe(1);
        result.Value.Rates.Single().Name.ShouldBe("Non-refundable");
    }

    [Fact]
    public async Task ReturnOnlyNonDeletedRatesAndAllFilterOptions()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnOnlyNonDeletedRatesAndAllFilterOptions));

        var result = await new RateService(dbContext).GetIndexAsync(new RateRequest.Index
        {
            RoomName = SingleRoom,
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Rates.Select(rate => rate.Name).ShouldBe(["Standard"]);
        result.Value.TotalCount.ShouldBe(1);

        // Filter choices should remain complete even while the current results are filtered.
        result.Value.RoomNames.ShouldBe([DoubleRoom, SingleRoom]);
        result.Value.Policies.ShouldBe([RatePolicies.NonRefundable, RatePolicies.Refundable]);
    }

    [Fact]
    public async Task KeepTotalCountIndependentOfTheCurrentPage()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(KeepTotalCountIndependentOfTheCurrentPage));

        var result = await new RateService(dbContext).GetIndexAsync(new RateRequest.Index
        {
            Take = 1,
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Rates.Count().ShouldBe(1);
        result.Value.TotalCount.ShouldBe(3);
    }

    /// <summary>
    /// refundable rates can be filtered too
    /// </summary>
    [Fact]
    public async Task FilterRefundableRates()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(FilterRefundableRates));

        var result = await new RateService(dbContext).GetIndexAsync(new RateRequest.Index
        {
            Policy = RatePolicies.Refundable,
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Rates.Select(rate => rate.Name).OrderBy(name => name).ShouldBe(["Flexible", "Standard"]);
    }

    /// <summary>
    /// each row has what the edit form needs, min nights and the policy values
    /// </summary>
    [Fact]
    public async Task ReturnTheMinNightsAndThePolicyOfEachRate()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnTheMinNightsAndThePolicyOfEachRate));

        var result = await new RateService(dbContext).GetIndexAsync(new RateRequest.Index());

        var nonRefundable = result.Value.Rates.Single(rate => rate.Name == "Non-refundable");
        nonRefundable.MinNights.ShouldBe(2);
        nonRefundable.IsRefundable.ShouldBeFalse();
        nonRefundable.IsActive.ShouldBeFalse();

        var flexible = result.Value.Rates.Single(rate => rate.Name == "Flexible");
        flexible.MinNights.ShouldBe(1);
        flexible.IsRefundable.ShouldBeTrue();
        flexible.FullRefundDays.ShouldBe(30);
        flexible.PartialRefundDays.ShouldBe(7);
        flexible.PartialRefundPercent.ShouldBe(50);
        flexible.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task ReturnIncludedServicesForEachRate()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(nameof(ReturnIncludedServicesForEachRate))
            .Options;
        await using var dbContext = new ApplicationDbContext(options);

        var room = new Room("101", new RoomType("Deluxe"));
        var rate = room.RoomType.AddRate("Package Deal", 150m);
        var breakfast = new ExtraService("Breakfast Buffet", 18m, ChargeCadence.PerNight, isPerPerson: true);
        rate.AddIncludedService(breakfast);

        dbContext.Rooms.Add(room);
        dbContext.ExtraServices.Add(breakfast);
        await dbContext.SaveChangesAsync();

        var result = await new RateService(dbContext).GetIndexAsync(new RateRequest.Index());

        result.IsSuccess.ShouldBeTrue();
        var packageRate = result.Value.Rates.Single(r => r.Name == "Package Deal");
        packageRate.IncludedServices.Count().ShouldBe(1);
        packageRate.IncludedServices.Single().Name.ShouldBe("Breakfast Buffet");
        packageRate.IncludedServices.Single().Price.ShouldBe(18m);
    }
}
