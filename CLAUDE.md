# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

Requires the .NET 10 SDK and Docker Desktop. Solution file: `Rise.sln`.

```bash
cp .env.example .env                                                     # once; set POSTGRES_PASSWORD (compose fails without it)
dotnet user-secrets set "ConnectionStrings:DatabaseConnection" "Host=localhost;Port=5433;Database=rise;Username=rise;Password=<.env password>"  # once, in src/Rise.Server
docker compose up -d                                                     # PostgreSQL on localhost:5433 (needed to run the app / add migrations)
docker compose --profile tools up -d                                     # + pgAdmin on http://localhost:5050 (server pre-registered)
dotnet build Rise.sln
dotnet test Rise.sln                                                     # all tests
dotnet test tests/Rise.Services.Tests                                    # one project
dotnet test --filter "FullyQualifiedName~RoomServiceShould.IgnoreDeletedBookings"  # one test

# Run the app (from src/Rise.Server) — serves API + Blazor client on https://localhost:5001, Swagger at /swagger (Development only)
dotnet watch --non-interactive
dotnet run

# Local test deployment: production image (Dockerfile) + own DB, http://localhost:8080 (independent of the dev compose)
docker compose -f docker-compose.local.yml up -d --build

# EF Core migrations (from src/, needs `dotnet tool install --global dotnet-ef`)
dotnet ef migrations add <Name> --startup-project Rise.Server --project Rise.Persistence
dotnet ef database update --startup-project Rise.Server --project Rise.Persistence
```

In Development, the server applies migrations and runs `DbSeeder` on startup (after `EnsureDeleted`). In other environments, it only does so when `Database:MigrateOnStartup` / `Database:Seed` are true (the Docker compose files set them). Outside Development the seeder only adds the static data (roles, admin, rooms, extra services, email templates); demo guests and bookings are Development-only (`SeedAsync(includeDemoData)`). With `Database:MigrateOnly` it migrates (and seeds if enabled) and exits; Kubernetes runs that as the `rise-migrate` Job. Staging and production run in Kubernetes (`.config/`); `docker-compose.prod.yml` is a single-server alternative the pipelines don't use. The Blazor client calls the API on its own origin (`HostEnvironment.BaseAddress`). The database is PostgreSQL in Docker (`docker-compose.yml`, db/user `rise`, password from the git-ignored `.env`). No passwords are committed: `appsettings.json` only holds an empty `DatabaseConnection` placeholder; the dev connection string comes from User Secrets (`ConnectionStrings:DatabaseConnection`, `UserSecretsId` in `Rise.Server.csproj`), non-dev environments must supply `ConnectionStrings__DatabaseConnection`. The only seeded user is `admin@example.com` (password `Rise-Admin-2026!`), read from `Database:Admin:Email`/`Password` (set only in `appsettings.Development.json`, compose files pass `SEED_ADMIN_*`), linked to a `Domain/Admins/Admin` entity. The only role is Administrator; there is no self-registration.

## Architecture

This template combines Clean Architecture, DDD and vertical slices. The project dependencies are:

- `Rise.Domain`: entities only. It has no EF or ASP.NET references and depends only on GuardClauses, Ardalis.Result and Serilog.
- `Rise.Shared`: contracts used by both the client and the server. These are service interfaces (`IRoomService`), request/response/DTO classes and FluentValidation validators. It never references Domain.
- `Rise.Persistence` → Domain: `ApplicationDbContext` (an `IdentityDbContext`), entity configurations, migrations and triggers.
- `Rise.Services` → Domain, Persistence, Shared: implementations of the Shared service interfaces. They use `ApplicationDbContext` directly; there is deliberately no repository abstraction.
- `Rise.Server` → everything, including Client: FastEndpoints host and composition root. It also serves the Blazor WASM client through `UseBlazorFrameworkFiles` + `MapFallbackToFile("index.html")`.
- `Rise.Client` → Shared only: Blazor WebAssembly. It has its **own** implementations of the Shared interfaces (e.g. `Client/Rooms/RoomService.cs`), which call the API over `HttpClient`.

### Adding a feature (follow the Rooms slice)

1. **Shared** `<Feature>/`: put the request types in a `static partial class <Feature>Request` with nested classes (`Create`, `Edit`, …), each with a nested `Validator : AbstractValidator<>`. Add the matching `<Feature>Response` partial class, `<Feature>Dto` nested DTOs and the `I<Feature>Service` interface returning `Task<Result<T>>`. Use `QueryRequest.SkipTake`/`Cursor<T>` for list queries; their `ToString()` builds the query string.
2. **Domain**: create an entity that inherits `Entity` (int `Id`, `CreatedAt`, `UpdatedAt`, `IsDeleted`; equality is by Id). Enforce invariants in property setters/constructors with `Guard.Against`. Add a private parameterless ctor for EF.
3. **Persistence**: create a configuration that inherits `EntityConfiguration<T>` and calls `base.Configure`; it is picked up automatically via `ApplyConfigurationsFromAssembly`. Add a `DbSet` to `ApplicationDbContext`, then add a migration. Tables use the singular class name, strings default to max length 4000, and decimals default to (18,2).
4. **Services**: implement the interface and register it in `ServiceCollectionExtensions.AddApplicationServices`.
5. **Server** `Endpoints/<Feature>/`: one class per endpoint, `Endpoint<TRequest, Result<TResponse>>`, which delegates to the service. Use `Policies(AppPolicies.X)` or `AllowAnonymous()` in `Configure`.
6. **Client**: write the `HttpClient` implementation of the interface, register it in `Client/Program.cs`, and add the Razor pages (code-behind in `.razor.cs`).

- take care to run dotnet format after a change, we have a CI pipeline which enforces that
### Cross-cutting conventions

- **Responses**: endpoints return `Ardalis.Result`, and auto-send is disabled (`ep.DontAutoSendResponse()`). `Processors/GlobalResponseSender` maps `ResultStatus` to HTTP codes (Invalid→400, NotFound→404, Conflict→409, Error→422, …). Return the right `Result.*` from services instead of throwing or setting status codes. The client deserializes the body as `Result<T>`.
- **Validation**: FastEndpoints discovers validators from the `Rise.Shared` assembly (configured in `Server/Program.cs`). The client uses the same validators via Blazored.FluentValidation.
- **User feedback (client)**: every page gives feedback the same way, never with hand-written Bulma `.notification` boxes or own message fields/helpers.
  - Outcome of an action (save, delete, switch on/off, send) → toast: inject `ToastService Toasts` (`Common/ToastService.cs`) and call `Toasts.FromResult(result, "Amenity 'X' saved.", "The amenity could not be saved.")` (returns true on success) or `Toasts.Success(...)` / `Toasts.Error(...)`. The single `<ToastHost />` lives in `MainLayout` and `AdminLayout`, don't add another. Max 3 toasts, success closes after 4 s, error after 8 s; bottom on phones (above the mobile bottom nav), top right from 769px.
  - Message that has to stay on screen (failed load of a page/list, error inside a form or dialog that stays open, a refused delete in a confirm box) → `<InlineAlert Message="@_error" />` (`Components/InlineAlert`). It renders nothing while the message is null/blank, so no `@if` is needed. `Kind="FeedbackKind.Success"` for a lasting success, child content goes under the message (e.g. `<InlineAlert Message="@Text["PleaseCorrectFields"]"><ValidationSummary /></InlineAlert>`). Errors use `role="alert"`, successes `role="status"`, so don't wrap it in another `role="alert"`.
  - Text from the server: `result.FirstError("fallback")` (`Common/ResultExtensions.cs`, server error → first validation error → fallback), never `result.Errors.FirstOrDefault()`.
  - Field validation stays as `<ValidationMessage class="help is-danger" />`; neutral hints (e.g. a missing translation) may stay as `notification is-info`/`is-warning`.
  - `ToggleSwitch` goes back by itself when the handler doesn't accept the change and blocks double clicks, `RowActions` asks the delete confirmation itself, so don't track pending ids or switch versions in the page.
  - Tests: register `private readonly ToastService _toasts = new();` with `Services.AddSingleton(_toasts)` and assert `_toasts.Items.ShouldHaveSingleItem()` (`Kind`, `Message`); inline alerts via `.inline-alert.is-error` / `.inline-alert-message`. Layout tests need a `ToastService` too.
- **Timestamps / soft delete**: `Persistence/Triggers/EntityBeforeSaveTrigger` sets `CreatedAt`/`UpdatedAt`. It also converts deletes into `IsDeleted = true` updates, so never set these fields manually. Note that no global query filter on `IsDeleted` exists yet.
- **Auth**: ASP.NET Identity with cookie auth. The client uses `CookieAuthenticationStateProvider` (which also implements `IAccountManager`) and `CookieHandler` on the `"SecureApi"` HttpClient. Role names live in `Shared/Identity/Roles.cs` (`AppRoles`), and policies live in `Policies.cs` (`AppPolicies`, registered with `AddPolicy` in both `Program.cs` files).
- **Logging**: Serilog is configured in `appsettings.json` (console + `Logs/` file). Mark sensitive DTO properties with Destructurama attributes so they are masked.
- **Traces and metrics**: OpenTelemetry in `Server/Telemetry/TelemetryExtensions.cs`, sent to Alloy only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set; only `/api` is traced, never put personal data in an `/api` path or a span tag. See `docs/OBSERVABILITY.md`.
- **GDPR**: read `docs/GDPR.md` before touching guests, bookings, payments, e-mails, logs, public endpoints or third-party assets, and go through its PR checklist.
- **PostgreSQL specifics**: the provider is set by `UseNpgsql` in `Server/Program.cs`. `DateTime` maps to `timestamp with time zone`, so only store UTC values (`DateTime.UtcNow`, `DateTimeKind.Utc`); Npgsql rejects Local/Unspecified kinds. String comparisons (`Contains`, `==`) are case-sensitive.

## Tests

xUnit + Shouldly everywhere; NSubstitute is available.
- Tests are named `<Subject>Should` and methods describe behavior, e.g. `IgnoreDeletedBookings`.
- `Rise.Client.Tests`: bUnit. Test classes inherit `BunitContext`, register fakes (e.g. `FakeRoomService`) and use `this.AddAuthorization().SetAuthorized(...)`. Their root namespace is `Rise.Client`.
- `Rise.Services.Tests`: every test that needs a database runs on real PostgreSQL. There is no EF InMemory. `Infrastructure/PostgresFixture` starts one `postgres:17-alpine` Testcontainer, applies the migrations and registers the `EntityBeforeSaveTrigger`. A database test class is `[Collection(DatabaseCollection.Name)]`, takes `PostgresFixture database` in its primary ctor and implements `IAsyncLifetime` with `InitializeAsync() => database.ResetAsync()`. Respawn empties all tables and restarts the ids before each test, so re-add data the migrations seed (e.g. `Fakers/VatRateSeed`). Get contexts with `database.CreateDbContext()`. Never give the service the context that seeded the data while it still tracks it: end seed helpers with `ChangeTracker.Clear()` or use a new context for arrange, act and assert, otherwise a missing `Include` goes unnoticed. The trigger stamps `CreatedAt` on insert, so set specific timestamps afterwards with `ExecuteUpdateAsync`. All database tests live in `Rise.Services.Tests` under the feature folder; there is no separate `Rise.Services.IntegrationTests` project. Docker must be running for `dotnet test` (on Windows, if Testcontainers can't find Docker Desktop, set `DOCKER_HOST=npipe://./pipe/dockerDesktopLinuxEngine`).
- `Rise.Server.IntegrationTests`: HTTP-level tests through the whole server (cookie login, policies, validation, `Result` → status code). `Infrastructure/RiseApiFactory` is a `WebApplicationFactory<Program>` on its own `postgres:17-alpine` Testcontainer; the server migrates and seeds the static data itself (environment `Testing`, no demo data). A test class is `[Collection(ApiCollection.Name)]` and takes `RiseApiFactory factory` in its primary ctor, so all classes share one server and container. Get the admin with `await factory.GetAdminClientAsync()` (logs in once and is shared: the login endpoint allows only 5 logins a minute per IP, so never log in per test; `factory.LoginAsAdminAsync()` only for a test that logs out), a visitor with `factory.CreateApiClient()` (`allowAutoRedirect: false` so a redirect is never followed; the API answers 401/403 itself, a refusal test accepts only those two codes). Data is not reset between tests: arrange through the admin API with the helpers in `Infrastructure/AdminApi` (`CreateRoomWithRateAsync`, `BookAsync`, `UniqueName`, `UniqueEmail`, `NextStay`), which create unique rooms, emails and stays, and only assert on the ids the test created. Read answers with `ReadValueAsync<T>()`. One class per admin feature: `Bookings/` (flow, list, matrix, cancel, refund decision), `Billing/`, `Rooms/` (rooms, rates, closures), `Guests/` (list, exports, GDPR erase), `Security/` (access and logout).


## Requirements
- The website should provide a luxiorios feeling to the customer 
- Build the Website mobilefirst, everything has to be responsive, a pwa mode is planed in the future

## Git
- make small and logical commits and push them on your own so the PR reviewer can see the story of creating the feature
Before any git or GitHub action (commit, push, branch, PR), read and follow the `github-workflow` skill (`.claude/skills/github-workflow/SKILL.md`).

