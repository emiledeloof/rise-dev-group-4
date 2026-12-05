using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rise.Persistence;
using Rise.Persistence.DataProtection;
using Rise.Services.Tests.Infrastructure;

namespace Rise.Services.Tests.Identity;

/// <summary>
/// the keys of the auth cookie in the database (<see cref="DataProtectionExtensions.AddSharedDataProtection"/>):
/// every "server" below is its own service provider, like a pod or the same pod after a deploy
/// </summary>
[Collection(DatabaseCollection.Name)]
public class SharedDataProtectionShould(PostgresFixture database) : IAsyncLifetime
{
    // same idea as the purpose the cookie handler uses for its tickets
    private const string Purpose = "Identity.Application";

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private ServiceProvider Server() => new ServiceCollection()
        .AddLogging()
        .AddDbContext<ApplicationDbContext>(o => o.UseNpgsql(database.ConnectionString))
        .AddSharedDataProtection()
        .BuildServiceProvider();

    private static IDataProtector Protector(IServiceProvider server)
        => server.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);

    [Fact]
    public async Task KeepTheKeysInTheDatabase()
    {
        await using var server = Server();

        Protector(server).Protect("admin ticket");

        await using var dbContext = database.CreateDbContext();
        var key = (await dbContext.DataProtectionKeys.ToListAsync()).ShouldHaveSingleItem();
        key.Xml.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task ReadACookieMadeByAnotherServer()
    {
        await using var pod1 = Server();
        await using var pod2 = Server();

        var cookie = Protector(pod1).Protect("admin ticket");

        Protector(pod2).Unprotect(cookie).ShouldBe("admin ticket");
    }

    [Fact]
    public async Task StillReadTheCookieAfterARestart()
    {
        string cookie;
        await using (var beforeDeploy = Server())
        {
            cookie = Protector(beforeDeploy).Protect("admin ticket");
        }

        await using var afterDeploy = Server();

        Protector(afterDeploy).Unprotect(cookie).ShouldBe("admin ticket");
    }

    // first deploy: the 3 pods find the table empty at the same time and each makes its own key,
    // a pod that meets a key it hasn't loaded reads the table again, so every cookie still works everywhere
    [Fact]
    public async Task ReadTheCookiesOfPodsThatStartedTogether()
    {
        await using var pod1 = Server();
        await using var pod2 = Server();
        await using var pod3 = Server();
        ServiceProvider[] pods = [pod1, pod2, pod3];

        var cookies = await Task.WhenAll(pods.Select(pod => Task.Run(() => Protector(pod).Protect("admin ticket"))));

        foreach (var cookie in cookies)
            foreach (var pod in pods)
                Protector(pod).Unprotect(cookie).ShouldBe("admin ticket");
    }

    // what happened before: a server with its own keys can't read the cookie of another one
    [Fact]
    public async Task NotBeReadByAServerWithItsOwnKeys()
    {
        await using var pod1 = Server();
        var cookie = Protector(pod1).Protect("admin ticket");

        // keys in memory only, nothing written on the machine running the tests
        var ownKeys = new EphemeralDataProtectionProvider().CreateProtector(Purpose);

        Should.Throw<CryptographicException>(() => ownKeys.Unprotect(cookie));
    }
}
