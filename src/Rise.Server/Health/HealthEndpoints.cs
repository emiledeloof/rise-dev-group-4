using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Rise.Persistence.HealthChecks;

namespace Rise.Server.Health;

/// <summary>
/// Endpoints of the Kubernetes probes (.config/base/deployment.yaml).
/// They answer 200 "Healthy" or 503 "Unhealthy", never the details: they are reachable from outside too.
/// </summary>
public static class HealthEndpoints
{
    public const string LivePath = "/health/live";
    public const string ReadyPath = "/health/ready";

    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        // startup and liveness probes: the process answers requests
        app.MapHealthChecks(LivePath, new HealthCheckOptions { Predicate = HealthCheckExtensions.IsLiveCheck })
            .AllowAnonymous();

        // readiness probe: the database can be reached too, otherwise the pod gets no traffic until it can
        app.MapHealthChecks(ReadyPath, new HealthCheckOptions { Predicate = HealthCheckExtensions.IsReadyCheck })
            .AllowAnonymous();

        return app;
    }
}
