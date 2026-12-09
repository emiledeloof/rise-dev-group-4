using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Rise.Persistence.DataProtection;

/// <summary>
/// The Data Protection keys encrypt and sign the admin auth cookie.
/// By default each server keeps its own keys in its file system: with 3 pods a cookie made by one pod is unreadable
/// for the others, and every deploy throws the keys away, so every admin is logged out.
/// Kept in the database instead, all pods share them and they survive a restart.
/// With a certificate configured, the keys are encrypted before they are written, so reading the table is not enough
/// to forge a cookie (see docs/AUTHENTICATION.md).
/// </summary>
public static class DataProtectionExtensions
{
    /// <summary>
    /// same name on every pod and every deploy, otherwise a key made under one install path can't be used by another
    /// </summary>
    public const string ApplicationName = "rise";

    /// <summary>
    /// section of the settings, DataProtection__Certificate etc. as environment variables
    /// </summary>
    public const string SectionName = "DataProtection";

    public static IServiceCollection AddSharedDataProtection(this IServiceCollection services, IConfiguration configuration)
    {
        var builder = services.AddDataProtection()
            .SetApplicationName(ApplicationName)
            .PersistKeysToDbContext<ApplicationDbContext>();

        var section = configuration.GetSection(SectionName);

        // * off without a certificate, like local development and the tests: the keys are then stored unencrypted
        var certificate = LoadCertificate(section, "Certificate", "CertificatePassword");
        if (certificate is null)
            return services;

        builder.ProtectKeysWithCertificate(certificate);

        // after a new certificate, the keys written with the previous one must stay readable, otherwise every admin is logged out
        var previous = LoadCertificate(section, "PreviousCertificate", "PreviousCertificatePassword");
        if (previous is not null)
            builder.UnprotectKeysWithAnyCertificate(previous);

        return services;
    }

    /// <summary>
    /// a .pfx file in base64 (fits in an environment variable), null when the setting is empty
    /// ! a value that can't be read stops the server: silently going back to unencrypted keys would hide the mistake
    /// </summary>
    private static X509Certificate2? LoadCertificate(IConfigurationSection section, string key, string passwordKey)
    {
        var base64 = section[key];
        if (string.IsNullOrWhiteSpace(base64))
            return null;

        X509Certificate2 certificate;
        try
        {
            certificate = X509CertificateLoader.LoadPkcs12(Convert.FromBase64String(base64), section[passwordKey]);
        }
        catch (Exception e) when (e is FormatException or CryptographicException)
        {
            throw new InvalidOperationException(
                $"{SectionName}:{key} is not a valid base64 .pfx file or {SectionName}:{passwordKey} is wrong.", e);
        }

        if (!certificate.HasPrivateKey)
            throw new InvalidOperationException($"{SectionName}:{key} has no private key, the keys could be encrypted but never read back.");

        return certificate;
    }
}
