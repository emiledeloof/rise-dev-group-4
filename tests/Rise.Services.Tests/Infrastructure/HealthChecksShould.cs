using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Rise.Persistence;
using Rise.Persistence.HealthChecks;

namespace Rise.Services.Tests.Infrastructure;

/// <summary>
/// The checks behind /health/live and /health/ready (Kubernetes probes), on a real database and on one that can't be reached.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class HealthChecksShould(PostgresFixture database)
{
    // nothing listens on this port, Timeout keeps the failing tests short
    private const string UnreachableDatabase = "Host=127.0.0.1;Port=1;Database=rise;Username=rise;Password=unused;Timeout=2";

    private string ReachableDatabase()
    {
        using var dbContext = database.CreateDbContext();
        return dbContext.Database.GetConnectionString()!;
    }

    /// <summary>
    /// same registration as the server, only the connection string changes
    /// </summary>
    private static HealthCheckService Checks(string connectionString) =>
        new ServiceCollection()
            .AddLogging()
            .AddDbContext<ApplicationDbContext>(o => o.UseNpgsql(connectionString))
            .AddRiseHealthChecks()
            .BuildServiceProvider()
            .GetRequiredService<HealthCheckService>();

    [Fact]
    public async Task BeReadyWhenTheDatabaseCanBeReached()
    {
        var report = await Checks(ReachableDatabase()).CheckHealthAsync(HealthCheckExtensions.IsReadyCheck);

        report.Status.ShouldBe(HealthStatus.Healthy);
        report.Entries.Keys.ShouldBe([HealthCheckExtensions.DatabaseCheckName]);
    }

    [Fact]
    public async Task NotBeReadyWhenTheDatabaseCantBeReached()
    {
        var report = await Checks(UnreachableDatabase).CheckHealthAsync(HealthCheckExtensions.IsReadyCheck);

        report.Status.ShouldBe(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task StayLiveWhenTheDatabaseCantBeReached()
    {
        // a restart can't fix the database, so liveness must not fail and make Kubernetes restart every pod
        var report = await Checks(UnreachableDatabase).CheckHealthAsync(HealthCheckExtensions.IsLiveCheck);

        report.Status.ShouldBe(HealthStatus.Healthy);
        report.Entries.ShouldBeEmpty();
    }
}
