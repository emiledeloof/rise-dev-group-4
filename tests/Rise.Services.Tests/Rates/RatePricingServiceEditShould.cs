using Microsoft.EntityFrameworkCore;
using Rise.Domain.ExtraServices;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Services.RatePricing;
using Rise.Shared.RatePricing;
using Shouldly;

namespace Rise.Services.Tests.Rates;

public class RatePricingServiceEditShould
{
    private static async Task<(ApplicationDbContext dbContext, Rate rate, ExtraService service1, ExtraService service2)> SetupTestDbAsync(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        var dbContext = new ApplicationDbContext(options);

        var room = new Room("101", new RoomType("Deluxe Room"));
        var service1 = new ExtraService("Breakfast", 15m, ChargeCadence.PerNight, isPerPerson: true);
        var service2 = new ExtraService("Parking", 10m, ChargeCadence.PerNight, isPerPerson: false);

        var rate = room.RoomType.AddRate("Standard", 100m);
        rate.IsActive = true;
        rate.SetIncludedServices([service1]);

        dbContext.Rooms.Add(room);
        dbContext.ExtraServices.AddRange(service1, service2);
        dbContext.Rates.Add(rate);
        await dbContext.SaveChangesAsync();

        return (dbContext, rate, service1, service2);
    }

    [Fact]
    public async Task PreserveIncludedServicesWhenIncludedServiceIdsIsNull()
    {
        var (dbContext, rate, service1, _) = await SetupTestDbAsync(nameof(PreserveIncludedServicesWhenIncludedServiceIdsIsNull));
        var sut = new RatePricingService(dbContext);

        var request = new RatePricingRequest.Edit
        {
            RateId = rate.Id,
            PricePerNight = 120m,
            IsActive = true,
            MinNights = 1,
            IsRefundable = false,
            IncludedServiceIds = null
        };

        var result = await sut.EditAsync(request);

        result.IsSuccess.ShouldBeTrue();
        var updated = await dbContext.Rates
            .Include(r => r.IncludedServices)
            .SingleAsync(r => r.Id == rate.Id);
        updated.PricePerNight.ShouldBe(120m);
        updated.IncludedServices.Count.ShouldBe(1);
        updated.IncludedServices.First().Id.ShouldBe(service1.Id);
    }

    [Fact]
    public async Task ClearIncludedServicesWhenIncludedServiceIdsIsEmpty()
    {
        var (dbContext, rate, _, _) = await SetupTestDbAsync(nameof(ClearIncludedServicesWhenIncludedServiceIdsIsEmpty));
        var sut = new RatePricingService(dbContext);

        var request = new RatePricingRequest.Edit
        {
            RateId = rate.Id,
            PricePerNight = 100m,
            IsActive = true,
            MinNights = 1,
            IsRefundable = false,
            IncludedServiceIds = []
        };

        var result = await sut.EditAsync(request);

        result.IsSuccess.ShouldBeTrue();
        var updated = await dbContext.Rates
            .Include(r => r.IncludedServices)
            .SingleAsync(r => r.Id == rate.Id);
        updated.IncludedServices.ShouldBeEmpty();
    }

    [Fact]
    public async Task UpdateIncludedServicesWhenIncludedServiceIdsIsProvided()
    {
        var (dbContext, rate, _, service2) = await SetupTestDbAsync(nameof(UpdateIncludedServicesWhenIncludedServiceIdsIsProvided));
        var sut = new RatePricingService(dbContext);

        var request = new RatePricingRequest.Edit
        {
            RateId = rate.Id,
            PricePerNight = 100m,
            IsActive = true,
            MinNights = 1,
            IsRefundable = false,
            IncludedServiceIds = [service2.Id]
        };

        var result = await sut.EditAsync(request);

        result.IsSuccess.ShouldBeTrue();
        var updated = await dbContext.Rates
            .Include(r => r.IncludedServices)
            .SingleAsync(r => r.Id == rate.Id);
        updated.IncludedServices.Count.ShouldBe(1);
        updated.IncludedServices.First().Id.ShouldBe(service2.Id);
    }

    [Fact]
    public async Task MakeARateRefundableWithThePickedPolicy()
    {
        var (dbContext, rate, _, _) = await SetupTestDbAsync(nameof(MakeARateRefundableWithThePickedPolicy));
        var policy = new RefundPolicy("Flexible", 30, 7, 50);
        dbContext.RefundPolicies.Add(policy);
        await dbContext.SaveChangesAsync();

        var result = await new RatePricingService(dbContext).EditAsync(new RatePricingRequest.Edit
        {
            RateId = rate.Id,
            PricePerNight = 100m,
            MinNights = 1,
            IsRefundable = true,
            RefundPolicyId = policy.Id,
        });

        result.IsSuccess.ShouldBeTrue();
        rate.CancellationPolicy.ShouldBe(CancellationPolicy.Refundable);
        rate.RefundPolicy.ShouldBe(policy);
    }

    [Fact]
    public async Task DropThePolicyWhenARateBecomesNonRefundable()
    {
        var (dbContext, rate, _, _) = await SetupTestDbAsync(nameof(DropThePolicyWhenARateBecomesNonRefundable));
        rate.MakeRefundable(new RefundPolicy("Flexible", 30, 7, 50));
        await dbContext.SaveChangesAsync();

        var result = await new RatePricingService(dbContext).EditAsync(new RatePricingRequest.Edit
        {
            RateId = rate.Id,
            PricePerNight = 100m,
            MinNights = 1,
            IsRefundable = false,
        });

        result.IsSuccess.ShouldBeTrue();
        rate.CancellationPolicy.ShouldBe(CancellationPolicy.NonRefundable);
        rate.RefundPolicy.ShouldBeNull();
    }

    [Fact]
    public async Task NotMakeARateRefundableWithAnUnknownPolicy()
    {
        var (dbContext, rate, _, _) = await SetupTestDbAsync(nameof(NotMakeARateRefundableWithAnUnknownPolicy));

        var result = await new RatePricingService(dbContext).EditAsync(new RatePricingRequest.Edit
        {
            RateId = rate.Id,
            PricePerNight = 150m,
            MinNights = 1,
            IsRefundable = true,
            RefundPolicyId = 42,
        });

        result.Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
        (await dbContext.Rates.AsNoTracking().SingleAsync()).PricePerNight.ShouldBe(100m);
    }
}
