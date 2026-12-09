# Testing strategy

This page explains how we test RISE: which kinds of tests we write, which project each kind lives in, which tools we use, and how the pipeline runs them. It ends with a checklist for a new feature.

The goal is simple: a change that breaks a booking, a price, an access rule or a page fails a test **before** it is merged. Every pull request to `main` runs all tests, and a red test blocks the merge.

All code links point to commit [`dcb97ee`](https://github.com/emiledeloof/rise-dev-group-4/tree/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850), so the line numbers stay correct when the code changes later.

## Overview

We have three test projects, one per layer of the architecture. Each project tests its layer and fakes only what lies outside our own code.

| Project | Tests | What it tests | Database | Fakes |
| --- | --- | --- | --- | --- |
| `Rise.Domain.Tests` | ~300 | Entities: constructors, invariants (`Guard.Against`), business rules such as settling a bill or cancelling rooms | none | Nothing, plain objects |
| `Rise.Services.Tests` | ~760 | Services on a **real PostgreSQL**, pricing, emails, PDF/Excel exports, endpoint access rules, logging | PostgreSQL in Docker (Testcontainers) | NSubstitute for external systems (Stripe, Google Places) |
| `Rise.Client.Tests` | ~1070 | Blazor pages and components, client services, the shared validators | none | Fake services (`Fake<Feature>Service`), bUnit |

The counts are test methods (`[Fact]` and `[Theory]`). A theory runs once per `InlineData` line, so the real number of test cases is higher.

```
                ┌──────────────────────────────┐
                │  Rise.Client.Tests (bUnit)   │  pages + components: render, click, type, submit
                └──────────────┬───────────────┘
                               │ fake Shared services (no HTTP, no server)
                ┌──────────────┴───────────────┐
                │      Rise.Services.Tests     │  services + rules of the server
                │   real PostgreSQL 17 (Docker) │  real SQL, migrations, trigger, constraints
                └──────────────┬───────────────┘
                               │ real entities
                ┌──────────────┴───────────────┐
                │       Rise.Domain.Tests      │  entities and invariants, no I/O
                └──────────────────────────────┘
```

What we don't have yet:

- **HTTP-level integration tests** (a test server that sends real requests through FastEndpoints). The access rules of the endpoints are covered by reflection tests instead (section 2.3). When we add them, they get their own `…IntegrationTests` project, see the [FastEndpoints docs](https://fast-endpoints.com/docs/integration-unit-testing#integration-testing).
- **End-to-end browser tests** (Playwright, Selenium). Flows that cross every layer, like a Stripe payment, are tested by hand on the local test deployment and on staging (see [DEPLOYMENT.md](DEPLOYMENT.md) and the Stripe section of the [README](../README.md#testing-stripe-payments-locally)).

## Tools

| Tool | Used for |
| --- | --- |
| [xUnit](https://xunit.net/) | Test framework in every project (`[Fact]`, `[Theory]` + `[InlineData]`, collection fixtures) |
| [Shouldly](https://docs.shouldly.org/) | Assertions: `result.Status.ShouldBe(ResultStatus.Conflict)`, `names.ShouldBe(...)`, `_toasts.Items.ShouldHaveSingleItem()` |
| [NSubstitute](https://nsubstitute.github.io/) | Mocks for systems we don't own, e.g. the Stripe gateway, and `Received(1)` checks |
| [bUnit](https://bunit.dev/) | Renders Blazor components in memory, finds elements with CSS selectors and fires clicks, inputs and submits |
| [Testcontainers](https://dotnet.testcontainers.org/) | Starts a real `postgres:17-alpine` container for the service tests |
| [Respawn](https://github.com/jbogard/Respawn) | Empties all tables and restarts the ids between two tests |
| coverlet + ReportGenerator | Code coverage, shown in the summary of every CI run |

## Conventions

These rules hold in every test project:

- **Naming.** The test class is `<Subject>Should` and every method finishes the sentence: `RoomServiceShould.IgnoreDeletedBookings`, `AmenitiesPageShould.KeepTheErrorOnThePageWhenTheLoadFails`. A failing test then reads like a broken requirement.
- **Same folders as the code.** `src/Rise.Services/Rooms/RoomService.cs` is tested in `tests/Rise.Services.Tests/Rooms/RoomServiceShould.cs`.
- **Arrange, act, assert.** Longer tests mark the three parts with a comment ([RoomServiceShould.cs#L104-L120](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Rooms/RoomServiceShould.cs#L104-L120)).
- **Theories for edge cases.** Boundaries go in one `[Theory]` with a comment per `InlineData` line instead of copies of the same test, e.g. every way a stay can overlap a booking ([RoomServiceShould.cs#L104-L109](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Rooms/RoomServiceShould.cs#L104-L109)).
- **Test data on purpose.** Data that tests a rule is added in a way that would break a lazy implementation, and a comment says so: "the expensive rate is added first on purpose, the service must still sort them cheapest first" ([RoomServiceShould.cs#L42-L45](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Rooms/RoomServiceShould.cs#L42-L45)). Personal data in tests is always fake (`example.com` addresses).
- **Check results, not exceptions.** Services return `Ardalis.Result`, so service tests assert `result.Status` / `result.IsSuccess` and the error text. Only entities throw (`ShouldThrow<ArgumentException>()`).
- **Known bugs stay visible.** A test for a bug that is not fixed yet is written anyway and marked `[Fact(Skip = "known bug, ..., remove Skip once ...")]`. It shows up as skipped in every run instead of being forgotten ([BookingServiceConcurrencyShould.cs#L25-L29](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Bookings/BookingServiceConcurrencyShould.cs#L25-L29), [RateShould.cs#L146-L150](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Domain.Tests/Rates/RateShould.cs#L146-L150), [WordingShould.cs#L17](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Branding/WordingShould.cs#L17)).

## 1. Domain tests

`Rise.Domain.Tests` references only `Rise.Domain`. The entities guard their own invariants, so these tests create entities directly and check that valid input is accepted and invalid input is refused. Seed data is not part of the domain, so its tests are in `Rise.Services.Tests/Seeding` (see [PERSISTENCE.md](PERSISTENCE.md#where-the-seed-data-lives)).

[RoomShould.cs#L17-L26](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Domain.Tests/Rooms/RoomShould.cs#L17-L26):

```csharp
[Theory]
[InlineData(null)]
[InlineData("   ")]
[InlineData("")]
public void NotBeCreatedWithAnInvalidRoomNumber(string? roomNumber)
{
    Action act = () => new Room(roomNumber!, new RoomType("Standard"));

    act.ShouldThrow<ArgumentException>();
}
```

Business rules that live in an entity (`BookingSettlementShould`, `BookingReviewShould`, `PaymentShould`, `PromotionCodeShould`, …) are tested here too. They need no database, so they are the fastest and the first place to test a rule.

## 2. Service tests on a real PostgreSQL

`Rise.Services.Tests` tests the services the way they run in production: against **PostgreSQL 17**, with the real migrations and the real save trigger. There is no EF InMemory provider. InMemory does not translate LINQ to SQL, does not enforce unique indexes or foreign keys, has no transactions or locks, and ignores the Postgres rules we depend on (case-sensitive strings, UTC-only timestamps). A test that is green on InMemory can still fail in production, so we don't use it.

About two thirds of the test classes use the database. The rest test code without I/O: price and refund calculators, PDF and Excel exports, e-mail rendering, the request logger and the security scans.

### 2.1 One container, a clean database per test

[PostgresFixture.cs#L21-L76](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Infrastructure/PostgresFixture.cs#L21-L76):

1. [L25](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Infrastructure/PostgresFixture.cs#L25): Testcontainers starts `postgres:17-alpine`, the same image as `docker-compose.yml` and production.
2. [L34-L38](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Infrastructure/PostgresFixture.cs#L34-L38): the schema is created with the real **migrations** (`MigrateAsync`), not `EnsureCreated`, so a broken migration fails the tests.
3. [L42-L50](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Infrastructure/PostgresFixture.cs#L42-L50): Respawn is prepared once. It skips `__EFMigrationsHistory` (otherwise EF thinks no migration was applied) and restarts the ids at 1, so an unknown id like 42 never hits a row by accident.
4. [L55-L64](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Infrastructure/PostgresFixture.cs#L55-L64): `CreateDbContext()` registers the same `EntityBeforeSaveTrigger` as the server, so `CreatedAt`, `UpdatedAt` and soft delete behave like in production. It optionally takes EF interceptors (section 2.2).
5. [L67-L72](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Infrastructure/PostgresFixture.cs#L67-L72): `ResetAsync` empties every table.

Starting one container for the whole run and only emptying the tables between tests is much faster than a new database per test. All database test classes join the same xUnit collection ([DatabaseCollection.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Infrastructure/DatabaseCollection.cs)), so they share the container and run one after the other, never resetting each other's data. Each class resets the database before every test ([RoomServiceShould.cs#L19-L28](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Rooms/RoomServiceShould.cs#L19-L28)):

```csharp
[Collection(DatabaseCollection.Name)]
public class RoomServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;
    ...
}
```

How the local database setup relates to this is described in [DEVELOPER_SETUP.md, section 3](DEVELOPER_SETUP.md#3-databases-for-testing).

### 2.2 Rules for a database test

- **Don't let the service reuse tracked entities.** If the service gets the context that just saved the test data, EF hands it the objects from its change tracker, and a missing `Include` in the service goes unnoticed. So a seed helper ends with `ChangeTracker.Clear()` ([RoomServiceShould.cs#L90-L98](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Rooms/RoomServiceShould.cs#L90-L98)), or the test uses a new context for arrange, act and assert.
- **Assert on what is stored.** The assert reads the data again with a fresh context and `AsNoTracking()`, not from the objects the service returned.
- **Re-add seeded data.** Respawn also empties tables the migrations fill (e.g. the VAT rates), so a test that needs them adds them again (`Fakers/VatRateSeed`).
- **Set timestamps afterwards.** The trigger stamps `CreatedAt` on insert, so a test that needs a specific date sets it with `ExecuteUpdateAsync` after saving.
- **Simulate concurrency with real contexts.** Each simulated request gets its own context, like one HTTP request each ([BookingServiceConcurrencyShould.cs#L34-L46](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Bookings/BookingServiceConcurrencyShould.cs#L34-L46)). To force a race at an exact moment, an EF `SaveChangesInterceptor` lets "another admin" save just before the service saves, and the test expects `ResultStatus.Conflict` ([BookingServiceCancelRoomsShould.cs#L427-L471](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Bookings/BookingServiceCancelRoomsShould.cs#L427-L471)).

External systems never get called: Stripe and the Google Places client are replaced with NSubstitute (`StripeWebhookServiceShould`, `GooglePlacesClientShould`). The one test that sends a real e-mail uses a custom `[MailpitFact]` that skips itself unless `MAILPIT_HOST` is set ([SmtpEmailServiceIntegrationShould.cs#L64-L73](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Email/SmtpEmailServiceIntegrationShould.cs#L64-L73)).

### 2.3 Rules that protect the whole server

This project also references `Rise.Server`, so it holds tests that scan the whole application. They catch mistakes nobody would write a test for:

| Test | What it protects |
| --- | --- |
| [AllEndpointsShould.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Security/AllEndpointsShould.cs#L20-L123) | Finds **every** endpoint class by reflection and runs its `Configure`. Each endpoint must be on the public list, on the logged-in list, or be `AdministratorsOnly`. A new endpoint without a policy, or a new `AllowAnonymous()`, fails the build. |
| `EndpointAccessShould` | Checks the expected access rule per endpoint by name, with a comment why (e.g. "its 409 would tell an anonymous caller whether an email is a guest"). |
| [ServiceRegistrationShould.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/ServiceRegistrationShould.cs#L10-L40) | Every `I…Service` interface in `Rise.Shared` is registered in `AddApplicationServices`. A missing registration compiles fine but would crash the endpoint at its first call. |
| `PersonalDataLoggingShould`, `GuestDetailLoggingShould` | Logs a request with the same Serilog setup as the server and checks that names, e-mails, phone numbers, addresses and guest tokens are masked (GDPR, see [GDPR.md](GDPR.md)). |
| `ResponseSenderShould`, `RequestLoggingShould` | The global processors: `ResultStatus` → HTTP status code, and the log level and fields of every request. |

Scanning tests guard the scan itself, so an empty list can't make them pass by accident ([AllEndpointsShould.cs#L66-L67](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Services.Tests/Security/AllEndpointsShould.cs#L66-L67)):

```csharp
// ! guards the scan itself, an empty list would make the loop below pass without checking anything
adminEndpoints.Count.ShouldBeGreaterThan(40);
```

## 3. Client tests (bUnit)

`Rise.Client.Tests` renders the Razor pages and components with bUnit. A test renders a component, finds elements with CSS selectors, clicks, types and submits, and then checks the markup and what was sent to the service. The root namespace is `Rise.Client`, so a test sits in the same namespace as the page it tests.

### 3.1 Base class

Test classes inherit our own `BunitContext` ([LocalizedBunitContext.cs#L14-L27](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Client.Tests/LocalizedBunitContext.cs#L14-L27)). It registers the services almost every page needs (VAT rates, site settings, contact) and a `TestAppTextProvider` that loads the real English texts from `AppText.en.json`. Tests therefore assert on the text the guest really sees.

### 3.2 A page test

[AmenitiesPageShould.cs#L16-L58](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Client.Tests/Amenities/AmenitiesPageShould.cs#L16-L58):

```csharp
public class AmenitiesPageShould : BunitContext
{
    private readonly FakeAmenityService _amenityService = new();
    private readonly ToastService _toasts = new();

    public AmenitiesPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IAmenityService>(_amenityService);
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void KeepTheErrorOnThePageWhenTheLoadFails()
    {
        _amenityService.IndexAnswer = Result.Error("down");
        var cut = Render<Amenities>();

        cut.Find(".inline-alert.is-error").TextContent.ShouldContain("could not be loaded");
    }
}
```

The building blocks:

| Part | How |
| --- | --- |
| Backend | A hand-written fake per feature, e.g. [FakeAmenityService.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Client.Tests/Amenities/FakeAmenityService.cs). Every answer is a property a test can replace (`IndexAnswer = Result.Error(...)`), and the last request is kept (`LastCreate`) to assert what the page sent. For a single call check, `Substitute.For<I…Service>()` + `Received(1)` is fine too. |
| Logged-in admin | `this.AddAuthorization().SetAuthorized(...).SetPolicies(AppPolicies.AdministratorsOnly)`. Leave it out to test what an anonymous guest sees. |
| User feedback | Register `ToastService` and assert `_toasts.Items.ShouldHaveSingleItem()` (`Kind`, `Message`). Lasting messages are checked with `.inline-alert.is-error` / `.inline-alert-message`. See "User feedback" in [CLAUDE.md](../CLAUDE.md). |
| Buttons | [ButtonFinderExtensions.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Client.Tests/ButtonFinderExtensions.cs): `cut.FindButton("Save")` finds shared buttons by their text. |
| JavaScript | `JSInterop.Mode = JSRuntimeMode.Loose` for pages that call JS (navigation lock, date picker), or set up the exact call when the test cares about it. |
| Logging | `Services.AddXunitLogger(outputHelper)` writes the component logs into the test output, which helps when a test fails. |

### 3.3 Validators

The FluentValidation validators live in `Rise.Shared` and run on both sides (the server via FastEndpoints, the client via Blazored.FluentValidation). They are tested as plain classes, mostly in the client project ([AmenityValidatorShould.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/tests/Rise.Client.Tests/Amenities/AmenityValidatorShould.cs)). The pattern: one valid request as a starting point, then one test per rule that breaks exactly one field and checks the error message.

## 4. Running the tests

Docker must be running, because `Rise.Services.Tests` starts its PostgreSQL container. The other two projects don't need Docker.

```bash
dotnet test Rise.sln                                                               # everything
dotnet test tests/Rise.Domain.Tests                                                # one project
dotnet test --filter "FullyQualifiedName~RoomServiceShould.IgnoreDeletedBookings"  # one test
```

On Windows, if Testcontainers can't find Docker Desktop, set the user environment variable `DOCKER_HOST=npipe://./pipe/dockerDesktopLinuxEngine` and restart the IDE or terminal.

## 5. Tests in the pipeline

[.github/workflows/ci.yaml](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/.github/workflows/ci.yaml) runs on every pull request to `main` that changes code. `ci` is a required check, so a PR can only be merged when all steps are green:

```
restore + NuGet CVE audit ─▶ deprecated packages ─▶ dotnet format ─▶ build (warnings = errors)
                                                                            │
                                                                            ▼
                                  dotnet test (all projects, hang timeout 2 min, coverage)
                                                                            │
                                                                            ▼
                                  coverage table in the job summary + HTML report as artifact
```

- [`--blame-hang-timeout 2m`](https://github.com/emiledeloof/rise-dev-group-4/blob/dcb97ee6b1f914ecac04f0acc8c3f9cef7972850/.github/workflows/ci.yaml#L82-L90) stops a test that hangs (e.g. a deadlock) and reports which one, instead of blocking the runner.
- The runner has Docker, so the PostgreSQL tests run in CI exactly like they do locally.
- Coverage is collected with coverlet and turned into a table by ReportGenerator. It is shown in the summary of the run, and the full HTML report can be downloaded for two days. We don't enforce a minimum percentage: a missing test for new behavior is caught in the review.

Run the same checks locally before you push:

```bash
dotnet format whitespace --verify-no-changes
dotnet build Rise.sln --warnaserror
dotnet test Rise.sln
```

## Checklist for a new feature

- **Domain:** a `<Entity>Should` test for every guard clause and business rule of the new entity.
- **Validators:** a `<Request>ValidatorShould` with a valid request and one test per rule.
- **Service:** a database test class (`[Collection(DatabaseCollection.Name)]`) for the success path and every `Result` status the service can return (Invalid, NotFound, Conflict, …). Clear the change tracker before acting, and assert on freshly loaded data.
- **Concurrency:** if two admins or guests can change the same row at once, a test with two contexts or an interceptor.
- **Endpoint:** a new anonymous or logged-in endpoint is added to the list in `AllEndpointsShould` on purpose; everything else is admin-only automatically.
- **Personal data:** new DTOs with guest data are masked and covered by a logging test (see [GDPR.md](GDPR.md)).
- **Client:** a `<Page>Should` test that renders the page with a fake service and covers loading, a failed load (inline alert), a successful action (toast) and a refused action.
- **Known bugs:** write the test anyway and mark it `Skip = "known bug, ..."` instead of leaving it out.
- `dotnet test Rise.sln` is green locally before you push.
