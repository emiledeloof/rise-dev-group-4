using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.ExtraServices;
using Rise.Domain.Settings;
using Rise.Services.IntegrationTests.Infrastructure;
using Rise.Services.VatRates;
using Rise.Shared.VatRates;

namespace Rise.Services.IntegrationTests.VatRates;

/// <summary>
/// the VAT rates against a real postgres database, for the filtered unique index and the decimals of the db
/// </summary>
[Collection(DatabaseCollection.Name)]
public class VatRateServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task SeedAsync()
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.AddItalianVatRates();
        dbContext.GeneralSettings.Add(new GeneralSettings(true, 22m));
        dbContext.ExtraServices.Add(new ExtraService("Breakfast", 15m, ChargeCadence.PerNight, isPerPerson: true, vatPercentage: 10m));
        await dbContext.SaveChangesAsync();
    }

    private async Task<int> IdOfAsync(decimal percentage)
    {
        await using var dbContext = database.CreateDbContext();
        return await dbContext.VatRates.Where(x => !x.IsDeleted && x.Percentage == percentage).Select(x => x.Id).SingleAsync();
    }

    [Fact]
    public async Task AddAPercentageAgainAfterItsRateWasDeleted()
    {
        await SeedAsync();
        var minimaId = await IdOfAsync(4m);

        // ? the fixture has no soft delete trigger, so the rate is marked deleted like the trigger does in the app
        await using (var dbContext = database.CreateDbContext())
        {
            var minima = await dbContext.VatRates.SingleAsync(x => x.Id == minimaId);
            minima.IsDeleted = true;
            await dbContext.SaveChangesAsync();
        }

        // the unique index only counts the rates that are not deleted
        await using (var dbContext = database.CreateDbContext())
            (await new VatRateService(dbContext).CreateAsync(new VatRateRequest.Create { Name = "Minima", Percentage = 4m })).IsSuccess.ShouldBeTrue();

        await using var assertContext = database.CreateDbContext();
        (await assertContext.VatRates.CountAsync(x => x.Percentage == 4m)).ShouldBe(2);
        (await assertContext.VatRates.CountAsync(x => x.Percentage == 4m && !x.IsDeleted)).ShouldBe(1);
    }

    [Fact]
    public async Task NotAllowTwoActiveRatesWithTheSamePercentageInTheDatabase()
    {
        await SeedAsync();

        await using var dbContext = database.CreateDbContext();
        dbContext.VatRates.Add(new VatRate("Duplicate", 22m));

        await Should.ThrowAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task MoveTheExtrasAndTheGlobalVatAlongWithAnEditedRate()
    {
        await SeedAsync();
        var reducedId = await IdOfAsync(10m);
        var standardId = await IdOfAsync(22m);

        await using (var dbContext = database.CreateDbContext())
        {
            var service = new VatRateService(dbContext);
            (await service.EditAsync(new VatRateRequest.Edit { VatRateId = reducedId, Name = "Ridotta", Percentage = 11m })).IsSuccess.ShouldBeTrue();
            (await service.EditAsync(new VatRateRequest.Edit { VatRateId = standardId, Name = "Ordinaria", Percentage = 23m })).IsSuccess.ShouldBeTrue();
        }

        await using var assertContext = database.CreateDbContext();
        (await assertContext.ExtraServices.SingleAsync()).VatPercentage.ShouldBe(11m);
        (await assertContext.GeneralSettings.SingleAsync()).VatPercentage.ShouldBe(23m);
    }

    [Fact]
    public async Task RefuseToDeleteARateThatIsInUse()
    {
        await SeedAsync();
        var reducedId = await IdOfAsync(10m);

        await using var dbContext = database.CreateDbContext();
        var result = await new VatRateService(dbContext).DeleteAsync(reducedId);

        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.ShouldHaveSingleItem().ShouldContain("Breakfast");
    }
}
