using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Rise.Server.Telemetry;

/// <summary>
/// Traces and metrics of the server, sent over OTLP to the collector of the cluster (Grafana).
/// Off unless OTEL_EXPORTER_OTLP_ENDPOINT is set, like Loki:Url, so local dev and the tests need no collector.
/// Logs are not sent here, they keep going to Loki through Serilog.
/// ! no personal data in a trace (docs/GDPR.md): only /api requests are traced (a page url can hold a booking token),
/// the instrumentation redacts query string values (eg ?searchTerm=) and Npgsql only records the SQL text, never the parameters
/// </summary>
public static class TelemetryExtensions
{
    /// <summary>
    /// service.name of the traces and metrics in Grafana
    /// </summary>
    public const string ServiceName = "rise";

    /// <summary>
    /// standard OpenTelemetry variable, eg http://alloy.monitoring:4318 in the cluster
    /// the exporter also reads OTEL_EXPORTER_OTLP_PROTOCOL, set to http/protobuf in appsettings.json (Alloy listens on 4318),
    /// it then adds /v1/traces and /v1/metrics to the endpoint itself
    /// </summary>
    public const string EndpointKey = "OTEL_EXPORTER_OTLP_ENDPOINT";

    // ActivitySource and Meter of the PostgreSQL driver, built into Npgsql, no extra package needed
    private const string Npgsql = "Npgsql";

    public static IServiceCollection AddTelemetry(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        if (string.IsNullOrWhiteSpace(configuration[EndpointKey]))
            return services;

        var lokiUrl = configuration["Loki:Url"];

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(ServiceName)
                .AddAttributes([new("deployment.environment.name", environment.EnvironmentName)]))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation(o => o.Filter = IsTraced)
                .AddHttpClientInstrumentation(o => o.FilterHttpRequestMessage = request => !IsLokiPush(request.RequestUri, lokiUrl))
                .AddSource(Npgsql)
                .AddOtlpExporter())
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter(Npgsql)
                .AddOtlpExporter());

        return services;
    }

    /// <summary>
    /// only the api, the Blazor files and pages are noise and a page url like /booking/details/{token} holds a secret of the guest
    /// </summary>
    public static bool IsTraced(HttpContext context) => context.Request.Path.StartsWithSegments("/api");

    /// <summary>
    /// the Serilog sink pushes the logs to Loki every few seconds, a trace for each push would hide the real ones
    /// </summary>
    public static bool IsLokiPush(Uri? requestUri, string? lokiUrl)
        => requestUri is not null
            && Uri.TryCreate(lokiUrl, UriKind.Absolute, out var loki)
            && Uri.Compare(requestUri, loki, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;
}
