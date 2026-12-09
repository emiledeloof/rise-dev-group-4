using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rise.Domain.Settings;
using Rise.Services.Email;
using Rise.Services.Settings;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Settings;

namespace Rise.Services.Tests.Settings;

/// <summary>
/// Tests for <see cref="SiteSettingsService"/> managing site-wide settings such as the CIN.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class SiteSettingsServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ReturnDefaultCinWhenSettingsRowDoesNotExist()
    {
        await using var dbContext = database.CreateDbContext();

        var result = await new SiteSettingsService(dbContext).GetAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Cin.ShouldBe(GeneralSettings.DefaultCin);
    }

    [Fact]
    public async Task ReturnStoredCinWhenSettingsRowExists()
    {
        await using var dbContext = database.CreateDbContext();
        var settings = new GeneralSettings(true, 10m);
        settings.UpdateCin("IT090036C2000CUSTOM");
        dbContext.GeneralSettings.Add(settings);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new SiteSettingsService(dbContext).GetAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Cin.ShouldBe("IT090036C2000CUSTOM");
    }

    [Fact]
    public async Task UpdateAndTrimCinWhilePreservingVatSettings()
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.GeneralSettings.Add(new GeneralSettings(true, 22m));
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new SiteSettingsService(dbContext).UpdateCinAsync(new SiteSettingsRequest.UpdateCin
        {
            Cin = "  IT090036C2000NEW99  ",
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Cin.ShouldBe("IT090036C2000NEW99");

        await using var assertContext = database.CreateDbContext();
        var saved = await assertContext.GeneralSettings.SingleAsync();
        saved.Cin.ShouldBe("IT090036C2000NEW99");
        saved.IsVatEnabled.ShouldBeTrue();
        saved.VatPercentage.ShouldBe(22m);
    }

    [Fact]
    public async Task CreateSingletonSettingsRowWhenMissingDuringUpdate()
    {
        await using var dbContext = database.CreateDbContext();

        var result = await new SiteSettingsService(dbContext).UpdateCinAsync(new SiteSettingsRequest.UpdateCin
        {
            Cin = "IT090036C2000SEED0",
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Cin.ShouldBe("IT090036C2000SEED0");
        await using var assertContext = database.CreateDbContext();
        var saved = await assertContext.GeneralSettings.SingleAsync();
        saved.Id.ShouldBe(GeneralSettings.SingletonId);
        saved.Cin.ShouldBe("IT090036C2000SEED0");
    }

    [Fact]
    public async Task ReturnTrimmedContactEmailWhenConfigured()
    {
        await using var dbContext = database.CreateDbContext();
        var options = Options.Create(new EmailOptions { AdminNotificationEmail = "  owner@custom.example.com  " });

        var result = await new SiteSettingsService(dbContext, options).GetAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ContactEmail.ShouldBe("owner@custom.example.com");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ReturnNullContactEmailWhenAdminNotificationEmailIsUnset(string? configuredEmail)
    {
        await using var dbContext = database.CreateDbContext();
        var options = Options.Create(new EmailOptions { AdminNotificationEmail = configuredEmail });

        var result = await new SiteSettingsService(dbContext, options).GetAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ContactEmail.ShouldBeNull();
    }
}
