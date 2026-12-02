using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rise.Domain.Email;
using Rise.Persistence;
using Rise.Services.IntegrationTests.Infrastructure;

namespace Rise.Services.IntegrationTests.Seeding;

/// <summary>
/// the seeder on a real postgres: staging and production seed without demo data and may seed an existing database again
/// </summary>
[Collection(DatabaseCollection.Name)]
public class DbSeederShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // a fresh scope per run, like one app start
    private async Task SeedAsync(bool includeDemoData)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Admin:Email"] = "admin@example.com",
                ["Database:Admin:Password"] = "Rise-Admin-2026!",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddScoped(_ => database.CreateDbContext());
        services.AddIdentityCore<IdentityUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        services.AddScoped<DbSeeder>();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync(includeDemoData);
    }

    private async Task<(int Rooms, int ExtraServices, int EmailTemplates, int Admins, int Users, int Guests, int Bookings)> CountAsync()
    {
        await using var dbContext = database.CreateDbContext();
        return (
            await dbContext.Rooms.CountAsync(),
            await dbContext.ExtraServices.CountAsync(),
            await dbContext.EmailTemplates.CountAsync(),
            await dbContext.Admins.CountAsync(),
            await dbContext.Users.CountAsync(),
            await dbContext.Guests.CountAsync(),
            await dbContext.Bookings.CountAsync());
    }

    [Fact]
    public async Task SeedOnlyStaticDataWithoutDemoData()
    {
        await SeedAsync(includeDemoData: false);

        var counts = await CountAsync();
        counts.Rooms.ShouldBeGreaterThan(0);
        counts.ExtraServices.ShouldBeGreaterThan(0);
        counts.EmailTemplates.ShouldBeGreaterThan(0);
        counts.Admins.ShouldBe(1);
        counts.Users.ShouldBe(1);
        counts.Guests.ShouldBe(0);
        counts.Bookings.ShouldBe(0);
    }

    [Fact]
    public async Task NotDuplicateDataWhenRunTwice()
    {
        await SeedAsync(includeDemoData: false);
        var afterFirstRun = await CountAsync();

        await SeedAsync(includeDemoData: false);

        (await CountAsync()).ShouldBe(afterFirstRun);
    }

    [Fact]
    public async Task AddMissingEmailTemplatesWithoutTouchingEditedOnes()
    {
        await SeedAsync(includeDemoData: false);
        await using (var dbContext = database.CreateDbContext())
        {
            // like a database seeded before the refund decision template existed, with an edited confirmation
            // a hard delete, Remove would only be turned into a soft delete by the trigger
            await dbContext.EmailTemplates
                .Where(t => t.Key == DefaultEmailTemplates.RefundDecisionKey)
                .ExecuteDeleteAsync();
            var confirmation = await dbContext.EmailTemplates.SingleAsync(t => t.Key == DefaultEmailTemplates.BookingConfirmationKey);
            confirmation.SetTranslation("en", "Edited subject", "<p>Edited body</p>");
            await dbContext.SaveChangesAsync();
        }

        await SeedAsync(includeDemoData: false);

        await using var check = database.CreateDbContext();
        (await check.EmailTemplates.SingleAsync(t => t.Key == DefaultEmailTemplates.RefundDecisionKey))
            .TranslationIn("en").Subject.ShouldBe(DefaultEmailTemplates.RefundDecisionSubject);
        var seeded = await check.EmailTemplates.SingleAsync(t => t.Key == DefaultEmailTemplates.BookingConfirmationKey);
        seeded.TranslationIn("en").Subject.ShouldBe("Edited subject");
        seeded.TranslationIn("nl").Subject.ShouldBe(DefaultEmailTemplates.BookingConfirmationSubjectNl);
    }
}
