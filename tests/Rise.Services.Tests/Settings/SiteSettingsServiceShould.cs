using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Persistence.Triggers;
using Rise.Services.Email;
using Rise.Services.Settings;
using Rise.Shared.Settings;

namespace Rise.Services.Tests.Settings;

/// <summary>
/// Tests for <see cref="SiteSettingsService"/> managing site-wide settings such as the CIN.
/// </summary>
public class SiteSettingsServiceShould
{
    private static ApplicationDbContext CreateDbContext(string databaseName)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName)
            .UseTriggers(o => o.AddTrigger<EntityBeforeSaveTrigger>())
            .Options);

    [Fact]
    public async Task ReturnDefaultCinWhenSettingsRowDoesNotExist()
    {
        await using var dbContext = CreateDbContext(nameof(ReturnDefaultCinWhenSettingsRowDoesNotExist));

        var result = await new SiteSettingsService(dbContext).GetAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Cin.ShouldBe(GeneralSettings.DefaultCin);
    }

    [Fact]
    public async Task ReturnStoredCinWhenSettingsRowExists()
    {
        await using var dbContext = CreateDbContext(nameof(ReturnStoredCinWhenSettingsRowExists));
        var settings = new GeneralSettings(true, 10m);
        settings.UpdateCin("IT090036C2000CUSTOM");
        dbContext.GeneralSettings.Add(settings);
        await dbContext.SaveChangesAsync();

        var result = await new SiteSettingsService(dbContext).GetAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Cin.ShouldBe("IT090036C2000CUSTOM");
    }

    [Fact]
    public async Task UpdateAndTrimCinWhilePreservingVatSettings()
    {
        await using var dbContext = CreateDbContext(nameof(UpdateAndTrimCinWhilePreservingVatSettings));
        dbContext.GeneralSettings.Add(new GeneralSettings(true, 22m));
        await dbContext.SaveChangesAsync();

        var result = await new SiteSettingsService(dbContext).UpdateCinAsync(new SiteSettingsRequest.UpdateCin
        {
            Cin = "  IT090036C2000NEW99  ",
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Cin.ShouldBe("IT090036C2000NEW99");

        var saved = await dbContext.GeneralSettings.SingleAsync();
        saved.Cin.ShouldBe("IT090036C2000NEW99");
        saved.IsVatEnabled.ShouldBeTrue();
        saved.VatPercentage.ShouldBe(22m);
    }

    [Fact]
    public async Task CreateSingletonSettingsRowWhenMissingDuringUpdate()
    {
        await using var dbContext = CreateDbContext(nameof(CreateSingletonSettingsRowWhenMissingDuringUpdate));

        var result = await new SiteSettingsService(dbContext).UpdateCinAsync(new SiteSettingsRequest.UpdateCin
        {
            Cin = "IT090036C2000SEED0",
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Cin.ShouldBe("IT090036C2000SEED0");
        var saved = await dbContext.GeneralSettings.SingleAsync();
        saved.Id.ShouldBe(GeneralSettings.SingletonId);
        saved.Cin.ShouldBe("IT090036C2000SEED0");
    }

    [Fact]
    public async Task ReturnTrimmedContactEmailWhenConfigured()
    {
        await using var dbContext = CreateDbContext(nameof(ReturnTrimmedContactEmailWhenConfigured));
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
        await using var dbContext = CreateDbContext($"{nameof(ReturnNullContactEmailWhenAdminNotificationEmailIsUnset)}_{configuredEmail?.Length ?? -1}");
        var options = Options.Create(new EmailOptions { AdminNotificationEmail = configuredEmail });

        var result = await new SiteSettingsService(dbContext, options).GetAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ContactEmail.ShouldBeNull();
    }
}
