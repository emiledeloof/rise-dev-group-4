using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Persistence;
using Rise.Services.ExtraServices;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.ExtraServices;
using Shouldly;
using Xunit;
using DomainCadence = Rise.Domain.ExtraServices.ChargeCadence;
using DomainExtraService = Rise.Domain.ExtraServices.ExtraService;
using Rise.Services.Tests.Fakers;

namespace Rise.Services.Tests.ExtraServices;

[Collection(DatabaseCollection.Name)]
public class ExtraServiceServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CreateExtraServiceSuccessfully()
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.AddItalianVatRates();
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();
        var service = new ExtraServiceService(dbContext, new FakeLanguageProvider());

        var result = await service.CreateAsync(new ExtraServiceRequest.Create
        {
            Name = "Breakfast Buffet",
            Price = 18m,
            Cadence = ChargeCadence.PerNight,
            IsPerPerson = true,
            Description = "Full English and continental buffet",
            VatPercentage = 10m,
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe("Breakfast Buffet");

        var saved = await dbContext.ExtraServices.SingleAsync();
        saved.Name.ShouldBe("Breakfast Buffet");
        saved.Price.ShouldBe(18m);
        saved.Cadence.ShouldBe(DomainCadence.PerNight);
        saved.IsPerPerson.ShouldBeTrue();
        saved.Description.ShouldBe("Full English and continental buffet");
        saved.VatPercentage.ShouldBe(10m);
        saved.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task RefuseAVatRateThatIsNotManaged()
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.AddItalianVatRates();
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new ExtraServiceService(dbContext, new FakeLanguageProvider()).CreateAsync(new ExtraServiceRequest.Create
        {
            Name = "Massage",
            Price = 60m,
            VatPercentage = 13m,
        });

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldHaveSingleItem().Identifier.ShouldBe(nameof(ExtraServiceRequest.Create.VatPercentage));
        (await dbContext.ExtraServices.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task RefuseDuplicateServiceNameRegardlessOfCase()
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.ExtraServices.Add(new DomainExtraService("Breakfast", 15m));
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var service = new ExtraServiceService(dbContext, new FakeLanguageProvider());

        var result = await service.CreateAsync(new ExtraServiceRequest.Create
        {
            Name = "  breakfast  ",
            Price = 20m
        });

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await dbContext.ExtraServices.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task GetIndexReturnsAllServicesOrderedByName()
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.ExtraServices.AddRange(
            new DomainExtraService("Parking", 10m, DomainCadence.PerNight, false),
            new DomainExtraService("Breakfast", 15m, DomainCadence.PerNight, true),
            new DomainExtraService("Cleaning", 40m, DomainCadence.Once, false));
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var service = new ExtraServiceService(dbContext, new FakeLanguageProvider());
        var result = await service.GetIndexAsync();

        result.IsSuccess.ShouldBeTrue();
        var names = result.Value.Services.Select(s => s.Name).ToList();
        names.ShouldBe(new[] { "Breakfast", "Cleaning", "Parking" });
    }

    [Fact]
    public async Task FilterOnlyActiveServices()
    {
        await using var dbContext = database.CreateDbContext();
        var activeService = new DomainExtraService("Active Service", 10m);
        var inactiveService = new DomainExtraService("Inactive Service", 10m);
        inactiveService.Deactivate();

        dbContext.ExtraServices.AddRange(activeService, inactiveService);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var service = new ExtraServiceService(dbContext, new FakeLanguageProvider());
        var result = await service.GetIndexAsync(onlyActive: true);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Services.Count().ShouldBe(1);
        result.Value.Services.Single().Name.ShouldBe("Active Service");
    }

    [Fact]
    public async Task EditExtraServiceSuccessfully()
    {
        await using var dbContext = database.CreateDbContext();
        var entity = new DomainExtraService("Bicycle", 10m, DomainCadence.PerNight, true);
        dbContext.ExtraServices.Add(entity);
        dbContext.AddItalianVatRates();
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var service = new ExtraServiceService(dbContext, new FakeLanguageProvider());

        var result = await service.EditAsync(new ExtraServiceRequest.Edit
        {
            Id = entity.Id,
            Name = "E-Bike Rental",
            Price = 25m,
            Cadence = ChargeCadence.Once,
            IsPerPerson = false,
            Description = "High-end electric bike",
            VatPercentage = 4m,
            IsActive = true
        });

        result.IsSuccess.ShouldBeTrue();

        var updated = await dbContext.ExtraServices.FindAsync(entity.Id);
        updated!.Name.ShouldBe("E-Bike Rental");
        updated.Price.ShouldBe(25m);
        updated.Cadence.ShouldBe(DomainCadence.Once);
        updated.IsPerPerson.ShouldBeFalse();
        updated.Description.ShouldBe("High-end electric bike");
        updated.VatPercentage.ShouldBe(4m);
    }

    [Fact]
    public async Task ActivateAndDeactivateService()
    {
        await using var dbContext = database.CreateDbContext();
        var entity = new DomainExtraService("Airport Shuttle", 50m);
        dbContext.ExtraServices.Add(entity);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var service = new ExtraServiceService(dbContext, new FakeLanguageProvider());

        // Active -> Inactive
        var result1 = await service.DeactivateAsync(entity.Id);
        result1.IsSuccess.ShouldBeTrue();
        (await dbContext.ExtraServices.FindAsync(entity.Id))!.IsActive.ShouldBeFalse();

        // Inactive -> Active
        var result2 = await service.ActivateAsync(entity.Id);
        result2.IsSuccess.ShouldBeTrue();
        (await dbContext.ExtraServices.FindAsync(entity.Id))!.IsActive.ShouldBeTrue();

        // Not found
        var notFound = await service.ActivateAsync(9999);
        notFound.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task OnlyOfferActiveExtrasToGuestsWithVat()
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.GeneralSettings.Add(new Rise.Domain.Settings.GeneralSettings(true, 10m));
        var spa = new DomainExtraService("Spa", 30m);
        spa.Deactivate();
        dbContext.ExtraServices.AddRange(new DomainExtraService("Breakfast", 15m, DomainCadence.PerNight, isPerPerson: true, vatPercentage: 10m), spa);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new ExtraServiceService(dbContext, new FakeLanguageProvider()).GetAvailableAsync();

        result.IsSuccess.ShouldBeTrue();
        var extra = result.Value.Services.ShouldHaveSingleItem();
        extra.Name.ShouldBe("Breakfast");
        extra.Price.ShouldBe(16.50m);
    }

    [Fact]
    public async Task ShowEachExtraToGuestsWithItsOwnVat()
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.GeneralSettings.Add(new Rise.Domain.Settings.GeneralSettings(true, 10m));
        dbContext.ExtraServices.AddRange(
            new DomainExtraService("Breakfast", 10m, vatPercentage: 10m),
            new DomainExtraService("Excursion", 100m, vatPercentage: 22m));
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new ExtraServiceService(dbContext, new FakeLanguageProvider()).GetAvailableAsync();

        result.Value.Services.Single(x => x.Name == "Breakfast").Price.ShouldBe(11m);
        result.Value.Services.Single(x => x.Name == "Excursion").Price.ShouldBe(122m);
    }

    [Fact]
    public async Task ShowAnEmptyListWhenNoExtraIsActive()
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.GeneralSettings.Add(new Rise.Domain.Settings.GeneralSettings(false, 0m));
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new ExtraServiceService(dbContext, new FakeLanguageProvider()).GetAvailableAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Services.ShouldBeEmpty();
    }
    [Fact]
    public async Task ShowTheExtraTextsInTheGuestLanguageWithEnglishAsFallback()
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.GeneralSettings.Add(new Rise.Domain.Settings.GeneralSettings(false, 0m));
        var breakfast = new DomainExtraService("Breakfast", 15m, description: "Served on the terrace.");
        breakfast.SetTranslation("nl", "Ontbijt", null);
        dbContext.ExtraServices.Add(breakfast);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new ExtraServiceService(dbContext, new FakeLanguageProvider("nl")).GetAvailableAsync();

        var extra = result.Value.Services.ShouldHaveSingleItem();
        extra.Name.ShouldBe("Ontbijt");
        extra.Description.ShouldBe("Served on the terrace.");
        extra.Translations.ShouldBeEmpty();
    }

    [Fact]
    public async Task SaveTheTranslationsAndKeepThemWhenAnEditSendsNone()
    {
        await using var arrange = database.CreateDbContext();
        arrange.AddItalianVatRates();
        await arrange.SaveChangesAsync();

        await using (var create = database.CreateDbContext())
        {
            var created = await new ExtraServiceService(create, new FakeLanguageProvider()).CreateAsync(new ExtraServiceRequest.Create
            {
                Name = "Breakfast",
                Price = 15m,
                VatPercentage = 22m,
                Translations = new() { ["fr"] = new ExtraServiceDto.Texts { Name = "Petit-déjeuner" } },
            });
            created.IsSuccess.ShouldBeTrue();

            var edited = await new ExtraServiceService(create, new FakeLanguageProvider()).EditAsync(new ExtraServiceRequest.Edit
            {
                Id = created.Value.Id,
                Name = "Breakfast buffet",
                Price = 15m,
                VatPercentage = 22m,
            });
            edited.IsSuccess.ShouldBeTrue();
        }

        await using var assert = database.CreateDbContext();
        var index = await new ExtraServiceService(assert, new FakeLanguageProvider()).GetIndexAsync();
        index.Value.Services.ShouldHaveSingleItem().Translations["fr"].Name.ShouldBe("Petit-déjeuner");
    }
}
