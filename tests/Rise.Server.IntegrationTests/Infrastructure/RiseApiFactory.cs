using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Rise.Shared.Identity.Accounts;
using Testcontainers.PostgreSql;

namespace Rise.Server.IntegrationTests.Infrastructure;

/// <summary>Runs the real server in memory on its own postgres container, so the tests go through the whole http pipeline.</summary>
public class RiseApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@integration.test";
    public const string AdminPassword = "Integration-Test-2026!";

    // same image as docker-compose so the tests run on the production engine
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    private readonly SemaphoreSlim adminLogin = new(1, 1);
    private HttpClient? adminClient;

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
        // all tests book as anonymous guests from the same IP
        builder.UseSetting("RateLimiting:BookingsPerIp", "1000");
    }

    /// <summary>A client that keeps cookies, https because the auth cookie is Secure.</summary>
    /// <param name="allowAutoRedirect">false to see the redirect to the login page instead of following it</param>
    public HttpClient CreateApiClient(bool allowAutoRedirect = true) =>
        CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = allowAutoRedirect,
        });

    /// <summary>Logs a new client in as the seeded admin, the cookie stays on the client.</summary>
    public async Task<HttpClient> LoginAsAdminAsync()
    {
        var client = CreateApiClient(allowAutoRedirect: false);
        var response = await client.PostAsJsonAsync("/api/identity/accounts/login",
            new AccountRequest.Login { Email = AdminEmail, Password = AdminPassword });
        response.EnsureSuccessStatusCode();
        return client;
    }

    /// <summary>
    /// The logged in admin, shared by all tests.
    /// ! the login endpoint allows 5 logins a minute per ip and every test client has the same ip, so log in only once
    /// </summary>
    public async Task<HttpClient> GetAdminClientAsync()
    {
        await adminLogin.WaitAsync();
        try
        {
            return adminClient ??= await LoginAsAdminAsync();
        }
        finally
        {
            adminLogin.Release();
        }
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        adminClient?.Dispose();
        adminLogin.Dispose();
        await DisposeAsync();
        await container.DisposeAsync();
    }
}
