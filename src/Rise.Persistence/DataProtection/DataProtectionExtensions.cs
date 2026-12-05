using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace Rise.Persistence.DataProtection;

/// <summary>
/// The Data Protection keys encrypt and sign the admin auth cookie.
/// By default each server keeps its own keys in its file system: with 3 pods a cookie made by one pod is unreadable
/// for the others, and every deploy throws the keys away, so every admin is logged out.
/// Kept in the database instead, all pods share them and they survive a restart.
/// </summary>
public static class DataProtectionExtensions
{
    /// <summary>
    /// same name on every pod and every deploy, otherwise a key made under one install path can't be used by another
    /// </summary>
    public const string ApplicationName = "rise";

    public static IServiceCollection AddSharedDataProtection(this IServiceCollection services)
    {
        services.AddDataProtection()
            .SetApplicationName(ApplicationName)
            .PersistKeysToDbContext<ApplicationDbContext>();

        return services;
    }
}
