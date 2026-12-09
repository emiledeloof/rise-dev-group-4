using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Rise.Persistence.HealthChecks;

/// <summary>
/// Health checks used by the Kubernetes probes (docs in .config/base/README.md, "Probes").
/// * live: the process answers, nothing else is checked
/// * ready: the database can be reached too, otherwise the pod gets no traffic
/// </summary>
public static class HealthCheckExtensions
{
    /// <summary>
    /// tag of the checks that decide if a pod may receive traffic
    /// </summary>
    public const string ReadyTag = "ready";

    public const string DatabaseCheckName = "database";

    /// <summary>
    /// ! no check at all: a database outage must not make Kubernetes restart every pod, it can't fix the database
    /// </summary>
    public static bool IsLiveCheck(HealthCheckRegistration registration) => false;

    public static bool IsReadyCheck(HealthCheckRegistration registration) => registration.Tags.Contains(ReadyTag);

    public static IServiceCollection AddRiseHealthChecks(this IServiceCollection services)
    {
        // opens a connection and runs a tiny query (CanConnectAsync), it doesn't read any table
        // a database that hangs instead of refusing is caught by the timeoutSeconds of the probe, not here
        services.AddHealthChecks()
            .AddDbContextCheck<ApplicationDbContext>(DatabaseCheckName, tags: [ReadyTag]);
        return services;
    }
}
