using Destructurama;
using FastEndpoints.Swagger;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Rise.Persistence;
using Rise.Persistence.DataProtection;
using Rise.Persistence.HealthChecks;
using Rise.Persistence.Triggers;
using Rise.Server.Health;
using Rise.Server.Identity;
using Rise.Server.Payments;
using Rise.Server.Processors;
using Rise.Server.Reviews;
using Rise.Server.Telemetry;
using Rise.Services;
using Rise.Services.Common;
using Rise.Services.Identity;
using Rise.Shared.Identity;
using Serilog.Events;
using Serilog.Sinks.Grafana.Loki;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateBootstrapLogger(); // Initial log setup, will be overwritten by Serilog, but we need a logger before Dependency Injection is activated.

try
{
    Log.Information("Starting web application");
    var builder = WebApplication.CreateBuilder(args);

    builder.Services
        .AddSerilog((_, lc) =>
        {
            lc.ReadFrom.Configuration(builder.Configuration) // Configuration in AppSettings.json
                .Destructure.UsingAttributes(); // Sensitive data logging

            // * loki only when an url is configured, for example in the environment of the server, local dev keeps console and file
            var lokiUrl = builder.Configuration["Loki:Url"];

            if (!string.IsNullOrWhiteSpace(lokiUrl))
            {
                lc.WriteTo.GrafanaLoki(
                    lokiUrl,
                    [new LokiLabel { Key = "app", Value = "rise" },
                    new LokiLabel { Key = "env", Value = builder.Environment.EnvironmentName }]);
            }
        })
        .AddIdentity<IdentityUser, IdentityRole>(o =>
        {
            o.Password.RequiredLength = 12;
            o.Password.RequireDigit = true;
            o.Password.RequireNonAlphanumeric = true;
        })
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .Services.AddDbContext<ApplicationDbContext>(o =>
        {
            // Empty placeholder in appsettings.json, overridden by User Secrets in development (see README)
            // and by the env var ConnectionStrings__DatabaseConnection in other environments.
            var connectionString = builder.Configuration.GetConnectionString("DatabaseConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException(
                    "Connection string 'DatabaseConnection' not found. In development run (in src/Rise.Server): " +
                    "dotnet user-secrets set \"ConnectionStrings:DatabaseConnection\" " +
                    "\"Host=localhost;Port=5433;Database=rise;Username=rise;Password=<POSTGRES_PASSWORD from .env>\". " +
                    "Other environments: set the env var ConnectionStrings__DatabaseConnection.");
            o.UseNpgsql(connectionString); // PostgreSQL, run it locally with `docker compose up -d` (see docker-compose.yml).
            o.EnableDetailedErrors();
            if (builder.Environment.IsDevelopment())
            {
                o.EnableSensitiveDataLogging(); // only enabled in development.
            }
            o.UseTriggers(options => options.AddTrigger<EntityBeforeSaveTrigger>()); // Handles all UpdatedAt, CreatedAt stuff.
        })
        .AddHttpContextAccessor()
        .AddScoped<ILanguageProvider, AcceptLanguageProvider>() // Language of the guest from the Accept-Language header.
        .AddScoped<ISessionContextProvider, HttpContextSessionProvider>() // Current user for the services (e.g. admin-only manual bookings).
        .AddApplicationServices(builder.Configuration) // You'll need to add your own services in this function call.
        .AddHostedService<ReviewSyncWorker>() // Copies the Google reviews into the db, off without GooglePlaces:PlaceId and ApiKey.
        .AddHostedService<PaymentLinkExpiryWorker>() // Ends the e-mailed payment links after 15 minutes, frees the rooms of unpaid online bookings.
        .AddHostedService<ReviewRequestWorker>() // Sends the review e-mail the day after a settled stay, off with ReviewRequests:Enabled false.
        .AddTelemetry(builder.Configuration, builder.Environment) // Traces and metrics over OTLP, off without OTEL_EXPORTER_OTLP_ENDPOINT.
        .AddRiseHealthChecks() // /health/live and /health/ready for the Kubernetes probes, ready also checks the database.
        .AddAuthorization(o => o.AddPolicy(AppPolicies.AdministratorsOnly, p => p.RequireRole(AppRoles.Administrator)))
        .AddFastEndpoints(o =>
        {
            o.IncludeAbstractValidators = true; // Include validators from abstract classes (see https://docs.fluentvalidation.net/en/latest/).
            o.Assemblies = [typeof(Rise.Shared.Search.SearchRequest).Assembly]; // Adds the validators from other assemblies
        });

    // Per-IP limits against lockout abuse on login and scripted spam on the anonymous write endpoints.
    // Over the limit the server answers with 429 Too Many Requests (not the default 503, which the client treats as offline).
    builder.Services.AddRateLimiter(o =>
    {
        o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        o.AddPolicy("login", ctx => PerIp(ctx, 5));
        o.AddPolicy("anonymous-write", ctx => PerIp(ctx, 40));
        // an unpaid booking holds its rooms 30 minutes, so 10 per 30 minutes keeps one IP from blocking the house
        // failed attempts count too (eg a 409 when a room was just taken), so a guest who retries isn't locked out
        // admins enter phone and e-mail bookings in a row, they are not limited; RateLimiting:BookingsPerIp lets tests raise it
        var bookingsPerIp = builder.Configuration.GetValue("RateLimiting:BookingsPerIp", 10);
        o.AddPolicy("booking-create", ctx => ctx.User.IsInRole(AppRoles.Administrator)
            ? RateLimitPartition.GetNoLimiter("admin")
            : RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = bookingsPerIp, Window = TimeSpan.FromMinutes(30) }));
    });

    static RateLimitPartition<string> PerIp(HttpContext ctx, int permitsPerMinute) =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown", // real client IP, set by UseForwardedHeaders
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitsPerMinute, Window = TimeSpan.FromMinutes(1) });

    // The API map is only exposed locally, never in deployed environments.
    if (builder.Environment.IsDevelopment())
    {
        builder.Services.SwaggerDocument(o =>
        {
            o.DocumentSettings = s =>
            {
                s.Title = "RISE API";
            };
        });
    }

    // Keys of the auth cookie in the database, shared by every pod and kept across deploys, encrypted with DataProtection:Certificate when set (docs/AUTHENTICATION.md).
    builder.Services.AddSharedDataProtection(builder.Configuration);

    // Auth cookie: made explicit instead of relying on the Identity defaults (SameSite=Lax, 14 days, SameAsRequest).
    builder.Services.ConfigureApplicationCookie(o =>
    {
        o.Cookie.HttpOnly = true; // not readable from JavaScript
        o.Cookie.SecurePolicy = CookieSecurePolicy.Always; // only sent over HTTPS, even if the proxy drops X-Forwarded-Proto
        o.Cookie.SameSite = SameSiteMode.Strict; // client and API share one origin; defence-in-depth, Lax already blocks cross-site POST
        o.ExpireTimeSpan = TimeSpan.FromHours(8); // idle timeout, renewed on activity
        o.SlidingExpiration = true;
        // The API answers 401/403 instead of redirecting to /Account/Login, which would fall back to index.html with a 200.
        o.Events.OnRedirectToLogin = context => RefuseApiOrRedirect(context, StatusCodes.Status401Unauthorized);
        o.Events.OnRedirectToAccessDenied = context => RefuseApiOrRedirect(context, StatusCodes.Status403Forbidden);
    });

    static Task RefuseApiOrRedirect(RedirectContext<CookieAuthenticationOptions> context, int statusCode)
    {
        if (context.Request.Path.StartsWithSegments("/api"))
            context.Response.StatusCode = statusCode;
        else
            context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    }

    var app = builder.Build();
    // Kubernetes migration Job: migrate (and optionally seed), then exit without serving.
    if (app.Configuration.GetValue<bool>("Database:MigrateOnly"))
    {
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
        if (app.Configuration.GetValue<bool>("Database:Seed"))
            await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync(includeDemoData: app.Environment.IsDevelopment());
        Log.Information("Database migrated, exiting");
        return;
    }
    // apply Database migraticons on startup, not so wise in production (Use Generated SQL Scripts) 
    // See: https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying?tabs=dotnet-core-cli
    if (app.Environment.IsDevelopment())
    {
        using (var scope = app.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var dbSeeder = scope.ServiceProvider.GetRequiredService<DbSeeder>();
            dbContext.Database.EnsureDeleted(); // Start every development run with a fresh, seeded database.

            dbContext.Database.Migrate(); // Creates the database if it doesn't exist and applies all migrations. See Readme.md for more info.
            await dbSeeder.SeedAsync(includeDemoData: true); // Seeds the static data plus demo guests and bookings.
        }
    }
    else if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
    {
        // Docker deployments (see docker-compose.local.yml): migrate without wiping, seeding is optional (DbSeeder skips existing data).
        // Outside Development only the static data is seeded, no demo guests or bookings.
        using var scope = app.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.Migrate();
        if (app.Configuration.GetValue<bool>("Database:Seed"))
            await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync(includeDemoData: false);
    }

    // Behind a reverse proxy (TLS terminated there) the original scheme and client IP come from the X-Forwarded-* headers.
    var forwardedHeaders = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    };
    forwardedHeaders.KnownIPNetworks.Clear(); // trust any proxy, the container port is only reachable through it
    forwardedHeaders.KnownProxies.Clear();
    app.UseForwardedHeaders(forwardedHeaders);
    // Tells browsers to use HTTPS only for this host; only sent on HTTPS requests (seen via X-Forwarded-Proto), never for localhost.
    if (!app.Environment.IsDevelopment())
        app.UseHsts();
    // The container only listens on HTTP (ASPNETCORE_HTTP_PORTS), HTTPS is handled by the reverse proxy.
    if (app.Configuration.GetValue("UseHttpsRedirection", true))
        app.UseHttpsRedirection();

    // Security headers on every response (static files, index.html fallback, API). See docs/AUTHENTICATION.md.
    // default-src covers everything not listed; base-uri, form-action and frame-ancestors have no fallback.
    var contentSecurityPolicy = string.Join("; ",
        "default-src 'self'",
        "script-src 'self' 'wasm-unsafe-eval'", // Blazor WASM needs to compile WebAssembly
        "style-src 'self' 'unsafe-inline'", // inline styles; fonts, Bulma and Font Awesome are self-hosted (no visitor IP sent to a CDN)
        "font-src 'self'", // self-hosted site fonts + Font Awesome webfonts (wwwroot/lib)
        "img-src 'self' data:", // data: icons in app.css; no Google review photos, they would send the visitor IP to Google
        "frame-src 'self' https://maps.google.com https://www.google.com", // Google Maps embed on /contact (loaded only after visitor clicks "Show map")
        "object-src 'none'",
        "base-uri 'self'",
        "form-action 'self'",
        "frame-ancestors 'none'");
    if (app.Environment.IsDevelopment())
        contentSecurityPolicy += "; connect-src 'self' ws: wss:"; // dotnet watch hot reload websocket
    app.Use(async (context, next) =>
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY"; // older browsers; frame-ancestors in the CSP is the modern version
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        if (!context.Request.Path.StartsWithSegments("/swagger")) // Swagger UI (Development only) uses inline scripts
            headers.ContentSecurityPolicy = contentSecurityPolicy;
        await next();
    });

    // Theses middlewares are strict in order of calling!
    app.UseBlazorFrameworkFiles() // Blazor is also served from the API.
        .UseStaticFiles()
        .UseDefaultExceptionHandler()
        .UseAuthentication()
        .UseAuthorization()
        .UseRateLimiter()
        .UseFastEndpoints(o =>
        {
            o.Endpoints.Configurator = ep =>
            {
                ep.DontAutoSendResponse();
                ep.PreProcessor<GlobalRequestLogger>(Order.Before);
                ep.PostProcessor<GlobalResponseSender>(Order.Before);
                ep.PostProcessor<GlobalResponseLogger>(Order.Before);
            };
        });
    if (app.Environment.IsDevelopment())
        app.UseSwaggerGen();
    app.MapHealthEndpoints(); // /health/live and /health/ready for the Kubernetes probes.
    app.MapFallbackToFile("index.html"); // Serves the Blazor app from the API, when no routes match.
    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException) // WebApplicationFactory stops the app with it in the tests
{
    Log.Fatal(ex, "An unhandled exception occured during bootstrapping");
    Environment.ExitCode = 1;
}
finally
{
    Log.CloseAndFlush();
}


