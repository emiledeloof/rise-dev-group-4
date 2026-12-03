using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Rise.Server.IntegrationTests.Infrastructure;

/// <summary>Runs the real server in memory on its own postgres container, so the tests go through the whole http pipeline.</summary>
public class RiseApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@integration.test";
    public const string AdminPassword = "Integration-Test-2026!";

    // same image as docker-compose so the tests run on the production engine
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public Task InitializeAsync() => container.StartAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // not Development, that one wipes the db and adds the demo bookings; the server migrates and seeds the static data itself
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DatabaseConnection", container.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Database:Seed", "true");
        builder.UseSetting("Database:Admin:Email", AdminEmail);
        builder.UseSetting("Database:Admin:Password", AdminPassword);
        // only needed to start, the tests never call Stripe
        builder.UseSetting("Stripe:SecretKey", "sk_test_not_configured");
    }

    /// <summary>A client that keeps cookies, https because the auth cookie is Secure.</summary>
    public HttpClient CreateApiClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        await container.DisposeAsync();
    }
}
