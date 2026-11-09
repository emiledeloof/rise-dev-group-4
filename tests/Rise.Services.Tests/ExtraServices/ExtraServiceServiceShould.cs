using Microsoft.EntityFrameworkCore;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.ExtraServices;
using Shouldly;
using Xunit;
using DomainCadence = Rise.Domain.ExtraServices.ChargeCadence;
using DomainExtraService = Rise.Domain.ExtraServices.ExtraService;

namespace Rise.Services.Tests.ExtraServices;

/// <summary>
/// tests for the extras a guest can pick, see <see cref="ExtraServiceService.GetAvailableAsync"/>
/// </summary>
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
    public async Task OnlyOfferActiveExtrasToGuestsWithVat()
    {
        // arrange, 10% VAT, an inactive spa and a deleted massage
        await using var dbContext = NewDbContext(nameof(OnlyOfferActiveExtrasToGuestsWithVat));
        dbContext.GeneralSettings.Add(new GeneralSettings(true, 10m));
        var spa = new DomainExtraService("Spa", 30m);
        spa.Deactivate();
        var massage = new DomainExtraService("Massage", 60m) { IsDeleted = true };
        dbContext.ExtraServices.AddRange(new DomainExtraService("Breakfast", 15m, DomainCadence.PerNight, isPerPerson: true), spa, massage);
        await dbContext.SaveChangesAsync();

        // act
        var result = await new ExtraServiceService(dbContext).GetAvailableAsync();

        // assert, 15 + 10% VAT
        result.IsSuccess.ShouldBeTrue();
        var extra = result.Value.Services.ShouldHaveSingleItem();
        extra.Name.ShouldBe("Breakfast");
        extra.Price.ShouldBe(16.50m);
    }

    [Fact]
    public async Task ShowAnEmptyListWhenNoExtraIsActive()
    {
        await using var dbContext = NewDbContext(nameof(ShowAnEmptyListWhenNoExtraIsActive));
        dbContext.GeneralSettings.Add(new GeneralSettings(false, 0m));
        await dbContext.SaveChangesAsync();

        var result = await new ExtraServiceService(dbContext).GetAvailableAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Services.ShouldBeEmpty();
    }
}
