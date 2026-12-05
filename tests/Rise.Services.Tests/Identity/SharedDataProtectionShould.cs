using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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

    private const string CertificatePassword = "test-only";

    // two certificates made for the tests, like the one ops makes with openssl
    private static readonly string CertificateA = NewCertificate("CN=rise-test-a");
    private static readonly string CertificateB = NewCertificate("CN=rise-test-b");

    /// <summary>
    /// a server like a pod, settings as the DataProtection__* environment variables of the cluster
    /// </summary>
    private ServiceProvider Server(string? certificate = null, string? previousCertificate = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["DataProtection:Certificate"] = certificate,
            ["DataProtection:CertificatePassword"] = certificate is null ? null : CertificatePassword,
            ["DataProtection:PreviousCertificate"] = previousCertificate,
            ["DataProtection:PreviousCertificatePassword"] = previousCertificate is null ? null : CertificatePassword,
        };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        return new ServiceCollection()
            .AddLogging()
            .AddDbContext<ApplicationDbContext>(o => o.UseNpgsql(database.ConnectionString))
            .AddSharedDataProtection(configuration)
            .BuildServiceProvider();
    }

    /// <summary>
    /// a self-signed certificate with its private key, as a base64 .pfx
    /// </summary>
    private static string NewCertificate(string subject)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(subject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        return Convert.ToBase64String(certificate.Export(X509ContentType.Pfx, CertificatePassword));
    }

    private async Task<string> StoredKeyXmlAsync()
    {
        await using var dbContext = database.CreateDbContext();
        return (await dbContext.DataProtectionKeys.ToListAsync()).ShouldHaveSingleItem().Xml!;
    }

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

    [Fact]
    public async Task StoreTheKeysUnencryptedWithoutACertificate()
    {
        await using var server = Server();

        Protector(server).Protect("admin ticket");

        var xml = await StoredKeyXmlAsync();
        xml.ShouldContain("<masterKey");
        xml.ShouldNotContain("encryptedSecret");
    }

    [Fact]
    public async Task EncryptTheKeysWithTheCertificate()
    {
        await using var server = Server(CertificateA);

        Protector(server).Protect("admin ticket");

        var xml = await StoredKeyXmlAsync();
        xml.ShouldContain("encryptedSecret");
        xml.ShouldNotContain("<masterKey");
    }

    [Fact]
    public async Task ReadACookieOnAnotherPodWithTheSameCertificate()
    {
        await using var pod1 = Server(CertificateA);
        await using var pod2 = Server(CertificateA);

        var cookie = Protector(pod1).Protect("admin ticket");

        Protector(pod2).Unprotect(cookie).ShouldBe("admin ticket");
    }

    // the point of the certificate: the table alone is not enough to read or forge a cookie
    [Fact]
    public async Task NotReadTheKeysWithoutTheCertificate()
    {
        await using var withCertificate = Server(CertificateA);
        var cookie = Protector(withCertificate).Protect("admin ticket");

        await using var withoutCertificate = Server();

        Should.Throw<CryptographicException>(() => Protector(withoutCertificate).Unprotect(cookie));
    }

    // ops replaces the certificate: with the old one as PreviousCertificate the admins stay logged in
    [Fact]
    public async Task KeepReadingTheKeysOfThePreviousCertificate()
    {
        await using var beforeRenewal = Server(CertificateA);
        var cookie = Protector(beforeRenewal).Protect("admin ticket");

        await using var afterRenewal = Server(CertificateB, previousCertificate: CertificateA);

        Protector(afterRenewal).Unprotect(cookie).ShouldBe("admin ticket");
    }

    [Fact]
    public void RefuseACertificateThatCantBeRead()
    {
        var error = Should.Throw<InvalidOperationException>(() => Server("not a certificate"));

        error.Message.ShouldContain("DataProtection:Certificate");
    }

    [Fact]
    public void RefuseACertificateWithAWrongPassword()
    {
        var settings = new Dictionary<string, string?>
        {
            ["DataProtection:Certificate"] = CertificateA,
            ["DataProtection:CertificatePassword"] = "wrong",
        };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddSharedDataProtection(configuration));
    }
}
