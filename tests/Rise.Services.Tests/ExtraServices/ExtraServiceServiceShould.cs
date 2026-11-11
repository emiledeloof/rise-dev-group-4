using Microsoft.EntityFrameworkCore;
using Rise.Persistence;
using Rise.Services.ExtraServices;
using Rise.Shared.ExtraServices;
using Shouldly;
using Xunit;
using DomainCadence = Rise.Domain.ExtraServices.ChargeCadence;
using DomainExtraService = Rise.Domain.ExtraServices.ExtraService;

namespace Rise.Services.Tests.ExtraServices;

public class ExtraServiceServiceShould
{
    private static ApplicationDbContext NewDbContext(string name)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task GetIndexReturnsAllServicesOrderedByName()
    {
        await using var dbContext = NewDbContext(nameof(GetIndexReturnsAllServicesOrderedByName));
        dbContext.ExtraServices.AddRange(
            new DomainExtraService("Parking", 10m, DomainCadence.PerNight, false),
            new DomainExtraService("Breakfast", 15m, DomainCadence.PerNight, true),
            new DomainExtraService("Cleaning", 40m, DomainCadence.Once, false));
        await dbContext.SaveChangesAsync();

        var service = new ExtraServiceService(dbContext);
        var result = await service.GetIndexAsync();

        result.IsSuccess.ShouldBeTrue();
        var names = result.Value.Services.Select(s => s.Name).ToList();
        names.ShouldBe(new[] { "Breakfast", "Cleaning", "Parking" });
    }

    [Fact]
    public async Task FilterOnlyActiveServices()
    {
        await using var dbContext = NewDbContext(nameof(FilterOnlyActiveServices));
        var activeService = new DomainExtraService("Active Service", 10m);
        var inactiveService = new DomainExtraService("Inactive Service", 10m);
        inactiveService.Deactivate();

        dbContext.ExtraServices.AddRange(activeService, inactiveService);
        await dbContext.SaveChangesAsync();

        var service = new ExtraServiceService(dbContext);
        var result = await service.GetIndexAsync(onlyActive: true);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Services.Count().ShouldBe(1);
        result.Value.Services.Single().Name.ShouldBe("Active Service");
    }
}
