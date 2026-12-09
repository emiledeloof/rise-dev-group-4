# Observability: traces and metrics (OpenTelemetry)

How the server reports what it does, where to look at it and how to try it on your machine.

## In short

- The server sends **traces** and **metrics** with [OpenTelemetry](https://opentelemetry.io/) over OTLP/HTTP to **Grafana Alloy** in the `monitoring` namespace of the cluster. You look at them in **Grafana**.
- **Logs are not part of it**: they keep going to Loki through Serilog (`Loki__Url`), see `appsettings.json`.
- It is **off unless `OTEL_EXPORTER_OTLP_ENDPOINT` is set**. Local development, the tests and the `rise-migrate` Job send nothing.
- **No personal data** goes into a trace or a metric (section 6).
- The code is in one file: [`src/Rise.Server/Telemetry/TelemetryExtensions.cs`](../src/Rise.Server/Telemetry/TelemetryExtensions.cs), called from `Program.cs` with `AddTelemetry(...)`.

## 1. Traces and metrics, what's the difference?

- A **trace** follows **one request** through the app. It is a tree of **spans**: the incoming `GET /api/rooms`, under it each SQL query, each call to Stripe or Google, with the time each one took. Use it to answer "why was *this* request slow or why did it fail?".
- A **metric** is a **number over time**: requests per second, response time, errors, memory, open database connections. Use it to answer "is the app healthy, is it getting slower?".

## 2. What is sent

### Traces

| Span | From | Example |
|---|---|---|
| Incoming request, **only `/api`** | ASP.NET Core instrumentation | `GET /api/content/{pageKey}`, status code, route |
| SQL query (child of the request) | Npgsql (built-in `ActivitySource` `Npgsql`) | `SELECT r."Id", ...` with `$1` placeholders, database, duration |
| Outgoing HTTP call | HttpClient instrumentation | Stripe API, Google Places API |

Left out on purpose:
- Blazor files and pages (`/_framework/...`, `/booking/details/{token}`): noise, and a page url can hold a guest's secret.
- The Serilog sink's pushes to Loki: one every few seconds, they would hide the real traces.
- Background workers (review sync, payment link expiry) have no incoming request, so their SQL queries show up as root spans named `postgresql`.

### Metrics

| Group | Examples |
|---|---|
| HTTP server (ASP.NET Core) | `http.server.request.duration` (per route and status code), `http.server.active_requests`, `aspnetcore.authentication.*`, `aspnetcore.routing.match_attempts` |
| HTTP client | `http.client.request.duration`, `http.client.open_connections` |
| .NET runtime | `dotnet.process.cpu.time`, `dotnet.process.memory.working_set`, `dotnet.gc.*`, `dotnet.thread_pool.*`, `dotnet.exceptions` |
| PostgreSQL (Npgsql) | `db.client.operation.duration`, `db.client.connection.count`, `db.client.connection.max` |

Every trace and metric carries `service.name = rise` and `deployment.environment.name` = `ASPNETCORE_ENVIRONMENT` (`Staging`, `Production`), so staging and production can be told apart.

Traces are sent in batches every few seconds, metrics **every 60 seconds** (`OTEL_METRIC_EXPORT_INTERVAL`, in ms).

## 3. Configuration

Standard OpenTelemetry variables, read from the configuration (environment variables or `appsettings.json`):

| Key | Value | Where |
|---|---|---|
| `OTEL_EXPORTER_OTLP_ENDPOINT` | `http://alloy.monitoring:4318` in the cluster, empty = off | empty in `appsettings.json`; staging/production: the ops `.env` files → `rise-secrets` (see [.config/README.md](../.config/README.md)) |
| `OTEL_EXPORTER_OTLP_PROTOCOL` | `http/protobuf` (port 4318) by default, `grpc` uses port 4317 | `appsettings.json` |
| `OTEL_METRIC_EXPORT_INTERVAL` | optional, ms between two metric exports, default `60000` | not set |

With `http/protobuf` the exporter adds `/v1/traces` and `/v1/metrics` to the endpoint itself: give only scheme, host and port.

The network policy `rise-egress` already lets the pods reach Alloy on 4317 and 4318 (`.config/base/networkpolicy.yaml`).

Pods only read `rise-secrets` at startup. After a change of the endpoint, `rise-server` has to restart (the ops playbook does it).

## 4. Look at it in Grafana

- **Traces**: Grafana → **Explore** → the Tempo data source → search with `service.name = rise`. Filter on `deployment.environment.name` for staging or production, sort by duration to find slow requests, open one to see its SQL spans.
- **Metrics**: Grafana → **Explore** → the metrics data source ops connected to Alloy → e.g. `http_server_request_duration_seconds` by `http_route`. (Dots become underscores in Prometheus-style names.)
- A trace has a trace id. Serilog writes the same `TraceId` in the log files (`outputTemplate` in `appsettings.json`), so a log line can be matched with its trace.

Ask ops for the names of the data sources if they are not obvious.

## 5. Try it on your machine

The app sends nothing in development unless you point it to a collector. The quickest way is a collector that prints what it receives.

1. Save this as `otel-collector.yaml` somewhere outside the repo:

   ```yaml
   receivers:
     otlp:
       protocols:
         http:
           endpoint: 0.0.0.0:4318
   exporters:
     debug:
       verbosity: detailed
   service:
     pipelines:
       traces:
         receivers: [otlp]
         exporters: [debug]
       metrics:
         receivers: [otlp]
         exporters: [debug]
   ```

2. Start it:

   ```bash
   docker run -d --name otel-collector -p 4318:4318 \
     -v "$(pwd)/otel-collector.yaml:/etc/otelcol-contrib/config.yaml" \
     otel/opentelemetry-collector-contrib:latest
   ```

3. Start the server with the endpoint (from `src/Rise.Server`):

   ```powershell
   $env:OTEL_EXPORTER_OTLP_ENDPOINT = 'http://localhost:4318'
   $env:OTEL_METRIC_EXPORT_INTERVAL = '10000'   # metrics every 10 s instead of 60
   dotnet run
   ```

4. Click around the site, then `docker logs otel-collector`: you see the `/api` spans with their `postgresql` child spans, and the metrics.
5. Clean up: `docker rm -f otel-collector`.

For a UI instead of text, the [.NET Aspire dashboard](https://learn.microsoft.com/dotnet/aspire/fundamentals/dashboard/standalone) also accepts OTLP: `docker run -d -p 18888:18888 -p 4318:18890 mcr.microsoft.com/dotnet/aspire-dashboard`, then open http://localhost:18888 (the login token is in `docker logs`).

## 6. Personal data (GDPR)

Traces are kept by the monitoring stack, so the same rules as for logs apply (see [GDPR.md](GDPR.md)):

- Only `/api` requests are traced. **Never put a token, e-mail or name in an `/api` path segment**, put it in the body or the query string.
- Query string values are replaced by `Redacted` by the instrumentation (`?searchTerm=Redacted`). **Don't turn that off** (`OTEL_DOTNET_EXPERIMENTAL_ASPNETCORE_DISABLE_URL_QUERY_REDACTION`).
- Request and response bodies are never recorded.
- Npgsql records the SQL text with `$1` placeholders, never the values. Keep user input in parameters (EF Core does it), never in SQL built with string concatenation.
- **Don't add tags with personal data** to a span (`Activity.SetTag("guest.email", ...)`), and no exception messages that contain them.
- Metrics only carry route templates (`/api/content/{pageKey}`), never values.

## 7. Add your own span or metric

Only when the built-in ones don't show what you need, e.g. how long the PDF generation of a bill takes.

```csharp
// in the service
private static readonly ActivitySource Source = new("Rise.Billing");

using var activity = Source.StartActivity("Generate bill PDF");
activity?.SetTag("rise.booking.id", bookingId); // an id, never a name or an e-mail
```

```csharp
// in TelemetryExtensions.AddTelemetry, or the span is never sent
.WithTracing(tracing => tracing
    .AddSource("Rise.Billing")
```

Metrics work the same way with a `Meter` and `.AddMeter("Rise.Billing")` under `WithMetrics`.

## 8. When nothing shows up

| Symptom | Check |
|---|---|
| No traces at all | Is `OTEL_EXPORTER_OTLP_ENDPOINT` set in the pod? `kubectl exec -n staging deploy/rise-server -- printenv OTEL_EXPORTER_OTLP_ENDPOINT` (or `-n production`). Did the pods restart after the secret changed? |
| Endpoint set, still nothing | Can the pod reach Alloy? The `rise-egress` network policy must allow `monitoring` / `app.kubernetes.io/name: alloy` on the port in the endpoint. Is the protocol right (4318 = `http/protobuf`, 4317 = `grpc`)? |
| Traces but no metrics | Wait 60 s, metrics are only sent once a minute. |
| A request you expect is missing | Only `/api` is traced. Pages and static files are not. |
| The app logs nothing about it | Export errors don't go through Serilog: the OpenTelemetry SDK drops what it can't send without failing the request. Test locally with the collector of section 5. |
