# Developer setup

> Portfolio question 13: *Explain your developer setup. How do you spin up the database (for dev/testing), what is the difference compared to the production environment? Explain the configuration files.*

> Code links point to a fixed commit (permalinks), so the highlighted lines stay correct even when the files change later.

## In short

- The app runs **natively** with `dotnet watch`. Only the database runs in **Docker**.
- Development uses a **throw-away database**: on every start it is deleted, migrated and seeded with demo data.
- Production runs the same code as a **Docker image** in **Kubernetes**. It gets all its settings and secrets from **environment variables**, and migrations run in a separate **Job**.
- **No secret is committed.** Locally, secrets live in a git-ignored `.env` file and in .NET User Secrets. In the cluster they live in a Kubernetes Secret.

## 1. Environments at a glance

| | Development | Local test deployment | Staging / Production |
|---|---|---|---|
| How the app runs | `dotnet watch` on the host | Production Docker image | Same image, 3 pods in k3s |
| `ASPNETCORE_ENVIRONMENT` | `Development` (`launchSettings.json`) | `Production` | `Staging` / `Production`, from `rise-secrets` (the `Dockerfile` default is `Production`) |
| URL | https://localhost:5001 | http://localhost:8080 | Traefik ingress, TLS at the proxy |
| Database | Postgres container from `docker-compose.yml` (port 5433) | Own Postgres container from `docker-compose.local.yml` | Dedicated DB server `10.11.2.113`, databases `devops-test` (staging) / `devops` (production) |
| Connection string from | User Secrets | `docker-compose.local.yml` + `.env` | Kubernetes Secret `rise-secrets` |
| Migrations | On every start, after `EnsureDeleted` | On startup (`Database__MigrateOnStartup=true`), data is kept | Separate `rise-migrate` Job (`Database__MigrateOnly=true`), pods never migrate |
| Seed data | Static data **+ demo guests and bookings** | Static data only (`APP_SEED=true` by default) | Static data only, and only if `Database__Seed=true` |

## 2. Spinning up the database for development

Requirements: .NET 10 SDK and Docker Desktop.

```bash
cp .env.example .env              # once: set POSTGRES_PASSWORD (git-ignored)
cd src/Rise.Server
dotnet user-secrets set "ConnectionStrings:DatabaseConnection" \
  "Host=localhost;Port=5433;Database=rise;Username=rise;Password=<same password as in .env>"
cd ../..
docker compose up -d              # PostgreSQL 17 on localhost:5433
docker compose --profile tools up -d   # optional: + pgAdmin on http://localhost:5050
cd src/Rise.Server && dotnet watch --non-interactive
```

How [`docker-compose.yml`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.yml) is set up:
- It uses **`postgres:17-alpine`** ([db service](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.yml#L7-L23)), the same engine and version as production and the integration tests. Behaviour that only exists in Postgres shows up locally: case-sensitive string comparisons, and `timestamp with time zone` accepting only UTC.
- It runs on **port 5433** instead of 5432 ([ports](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.yml#L15-L16)), so it doesn't clash with a Postgres already installed on the laptop.
- `POSTGRES_PASSWORD` uses the `:?` syntax ([line](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.yml#L14)), so **compose refuses to start without a password**. No default password can end up in git by accident.
- A **[healthcheck](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.yml#L19-L23)** (`pg_isready`) runs, and pgAdmin [waits for it](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.yml#L51-L53).
- **pgAdmin** sits behind a compose [*profile*](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.yml#L28) (`tools`), so it only starts when you ask for it. The server is pre-registered via [`docker/pgadmin/servers.json`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker/pgadmin/servers.json) ([mount](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.yml#L48)), and a small [entrypoint](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.yml#L38-L44) writes the password into a `pgpass` file, so you never have to type it.
- Data lives in the named volume [`rise-db-data`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.yml#L55-L56). `docker compose down -v` deletes it. That is needed after changing the password, because Postgres only applies it when the volume is first created.

### What happens when the server starts in Development
See [`src/Rise.Server/Program.cs`, lines 96–107](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L96-L107) (shortened):

```csharp
if (app.Environment.IsDevelopment())
{
    dbContext.Database.EnsureDeleted();  // fresh database on every run
    dbContext.Database.Migrate();        // apply all EF Core migrations
    await dbSeeder.SeedAsync(includeDemoData: true);
}
```

Every developer and every run starts from the **same known state**. A broken migration fails immediately on startup. You never have to think about leftover test data.

[`DbSeeder.SeedAsync`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Persistence/DbSeeder.cs#L20-L39) is split into two parts:
- **Static data** (all environments): the [Administrator role](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Persistence/DbSeeder.cs#L41-L47), the [admin user](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Persistence/DbSeeder.cs#L49-L80), the [3 real rooms](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Persistence/DbSeeder.cs#L82-L159) with room types, rates, photos, bed configurations and amenities in 6 languages, the [extra services](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Persistence/DbSeeder.cs#L270) and the [email templates](https://github.com/emiledeloof/rise-dev-group-4/blob/46ce4ad591b7201f1f30722cf22fc61feeb705bd/src/Rise.Persistence/DbSeeder.cs#L315-L329) (the booking confirmation). The admin login is not hard-coded: it is [read from `Database:Admin:Email` / `Password`](https://github.com/emiledeloof/rise-dev-group-4/blob/46ce4ad591b7201f1f30722cf22fc61feeb705bd/src/Rise.Persistence/DbSeeder.cs#L44-L51), and seeding fails if they are missing.
- **Demo data** (Development only): [3 guests](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Persistence/DbSeeder.cs#L176-L190) and [7 bookings](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Persistence/DbSeeder.cs#L192-L268) that cover the interesting cases: paid, open, deposit plus remainder, bill lines with a cash payment, fully cancelled and refunded, and partly cancelled with the refund still pending.

Every step [checks whether its table is already filled](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Persistence/DbSeeder.cs#L84-L85), so running the seeder again on an existing database is safe.

## 3. Databases for testing

| Test project | Database | Why |
|---|---|---|
| `Rise.Domain.Tests` | none | Pure domain logic |
| `Rise.Services.Tests` | EF Core **InMemory** provider | Very fast, no Docker needed, good for service logic |
| `Rise.Services.IntegrationTests` | **Real PostgreSQL via Testcontainers** | Catches what InMemory can't: real SQL, constraints, case-sensitivity, UTC timestamps, migrations |
| `Rise.Client.Tests` | none (bUnit + fake services) | UI components only |

[`PostgresFixture`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/tests/Rise.Services.IntegrationTests/Infrastructure/PostgresFixture.cs) starts [**one** `postgres:17-alpine` container](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/tests/Rise.Services.IntegrationTests/Infrastructure/PostgresFixture.cs#L13) for the whole test run. It [applies the **real migrations**](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/tests/Rise.Services.IntegrationTests/Infrastructure/PostgresFixture.cs#L18-L37), not `EnsureCreated`, so a broken migration also breaks the tests. Between tests, [**Respawn**](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/tests/Rise.Services.IntegrationTests/Infrastructure/PostgresFixture.cs#L49-L54) empties all tables except `__EFMigrationsHistory`. That is much faster than creating a new database per test. The only requirement is that Docker runs. CI runs all four projects with [`dotnet test`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.github/workflows/ci.yaml#L78-L85) and also checks [`dotnet format`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.github/workflows/ci.yaml#L67-L70) and the build with strict code analysis ([`.github/workflows/ci.yaml`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.github/workflows/ci.yaml)).

## 4. Local test deployment (production-like on the laptop)

```bash
docker compose -f docker-compose.local.yml up -d --build    # http://localhost:8080
docker compose -f docker-compose.local.yml down -v          # stop and wipe its database
```

This [builds the **real production image**](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.local.yml#L27-L29) from the [`Dockerfile`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/Dockerfile) and starts it with its **own** Postgres container. It runs next to the dev database without touching it. Use it to check things that only differ in production before pushing: `Production` environment, [plain HTTP behind a proxy](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L118-L128) (`UseHttpsRedirection=false`), [migrations without wiping data](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L108-L116), and the non-root container user. Details: [`docs/DEPLOYMENT.md`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docs/DEPLOYMENT.md).

## 5. Differences compared to production

| Topic | Development | Production |
|---|---|---|
| Database lifetime | Deleted on every start | Persistent; backed up before each release ([`uat.yaml`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.github/workflows/uat.yaml#L76-L92)) |
| Who migrates | The app itself on startup | A dedicated Kubernetes Job ([`migrate-job.yaml`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.config/base/migrate-job.yaml#L25-L30), handled in [`Program.cs`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L84-L93)) before the new pods start. Three replicas never run the same migration at once |
| Seed | Static + demo data | Static data only, opt-in with `Database__Seed`, so the customer can start right away without fake bookings |
| Secrets | `.env` + User Secrets on the developer's machine | Kubernetes Secret `rise-secrets`, injected as environment variables ([`envFrom`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.config/base/deployment.yaml#L40-L46)) |
| HTTPS | Kestrel with the dev certificate on :5001 | TLS terminated at the Traefik ingress. The container [listens on HTTP :8080](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/Dockerfile#L25-L27) and [reads `X-Forwarded-*`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L118-L125) |
| Logging | Console at `Information` + `Logs/` files | Console at `Warning`, a per-pod log volume, optionally Grafana Loki ([`Loki__Url`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L34-L41)) |
| Stripe | Test keys from User Secrets + `stripe listen` | Keys from the secret, real webhook endpoint |
| Deployment | — | Push to `main` → [`staging.yaml`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.github/workflows/staging.yaml#L97-L100) builds the image → Argo CD syncs `overlays/staging`. Tag `vX.Y.Z` → `uat.yaml` → `release` branch → `overlays/production` |

What stays **the same** everywhere: the code, the Postgres engine (17), the migrations, and the configuration *keys*. Only the values differ per environment.

## 6. Configuration files

.NET builds the configuration from several layers. **Later layers override earlier ones**:

```
appsettings.json → appsettings.{Environment}.json → User Secrets (Development only) → environment variables
```

An environment variable uses `__` as the section separator, so `Database__Seed=true` overrides `"Database": { "Seed": ... }`.

| File | Committed | Purpose |
|---|---|---|
| [`src/Rise.Server/appsettings.json`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/appsettings.json#L1-L13) | yes | Base config for all environments: an **empty** `DatabaseConnection` placeholder, `Database:MigrateOnStartup` / `Database:Seed` (both `false`), Serilog sinks and levels, Stripe currency and redirect URLs, `Loki:Url` |
| [`src/Rise.Server/appsettings.Development.json`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/appsettings.Development.json) | yes | Only the differences for Development, e.g. more verbose console logging and the [dev admin login](https://github.com/emiledeloof/rise-dev-group-4/blob/46ce4ad591b7201f1f30722cf22fc61feeb705bd/src/Rise.Server/appsettings.Development.json#L8-L13) (`Database:Admin`) |
| [`src/Rise.Server/Properties/launchSettings.json`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Properties/launchSettings.json#L4-L12) | yes | `dotnet run` / `watch` profile: URL `https://localhost:5001` and `ASPNETCORE_ENVIRONMENT=Development` |
| User Secrets (`%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`) | **no**, outside the repo | Developer's connection string and Stripe test keys. Bound to the project via [`UserSecretsId` in `Rise.Server.csproj`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Rise.Server.csproj#L7) |
| [`.env.example`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.env.example) → `.env` | example yes, `.env` **no** | Values for the compose files: Postgres DB, user, password and port, and for the Docker deployments `APP_PORT`, `APP_SEED`, `SEED_ADMIN_EMAIL` / `SEED_ADMIN_PASSWORD`, Stripe keys |
| [`docker-compose.yml`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.yml) | yes | Dev infrastructure: Postgres + optional pgAdmin |
| [`docker-compose.local.yml`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.local.yml) | yes | Production image + own DB on the laptop, [sets the `Database__*` / `Stripe__*` environment variables](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.local.yml#L36-L44) |
| [`docker-compose.prod.yml`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.prod.yml) | yes | Preparation for a Docker-only server deployment. Every Stripe value is [*required* (`:?`)](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.prod.yml#L17-L25), seeding is off by default |
| [`Dockerfile`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/Dockerfile) | yes | Multi-stage build ([SDK](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/Dockerfile#L4-L18) → [slim ASP.NET runtime](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/Dockerfile#L20-L35)). It [restores first for layer caching](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/Dockerfile#L7-L14), then [sets `Production`, port 8080, `UseHttpsRedirection=false`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/Dockerfile#L25-L28) and a [non-root user](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/Dockerfile#L33) |
| [`.config/base`](https://github.com/emiledeloof/rise-dev-group-4/tree/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.config/base) + [`.config/overlays/{staging,production}`](https://github.com/emiledeloof/rise-dev-group-4/tree/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.config/overlays) | yes | Kubernetes manifests (Kustomize). The base sets [`Database__MigrateOnStartup=false` in the pods](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.config/base/deployment.yaml#L44-L46) and [`Database__MigrateOnly=true` in the Job](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.config/base/migrate-job.yaml#L29-L30). The overlays set the namespace, the image tag and the ingress host. Secrets come from `rise-secrets`, which is not in git |

The most important flags in the code:

| Key | Effect |
|---|---|
| `ConnectionStrings:DatabaseConnection` | PostgreSQL connection ([`UseNpgsql` in `Program.cs`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L50-L57)) |
| `Database:MigrateOnStartup` | Outside Development: [migrate on startup without deleting data](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L108-L116) |
| `Database:MigrateOnly` | [Migrate (and optionally seed), then **exit**](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L84-L93). Used by the Kubernetes Job |
| `Database:Seed` | Outside Development: run the [static part of `DbSeeder`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L113-L115) |
| `Database:Admin:Email`, `Database:Admin:Password` | Login of the seeded admin, [required when seeding](https://github.com/emiledeloof/rise-dev-group-4/blob/46ce4ad591b7201f1f30722cf22fc61feeb705bd/src/Rise.Persistence/DbSeeder.cs#L44-L51). Only `appsettings.Development.json` sets them, the compose files pass `SEED_ADMIN_*` |
| `UseHttpsRedirection` | [`false` behind the reverse proxy](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L126-L128) |
| `Stripe:*`, `Loki:Url` | External services |

## 7. Important code blocks

| What | Link |
|---|---|
| Dev database + pgAdmin | [`docker-compose.yml` L6–53](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.yml#L6-L53) |
| Template for local secrets | [`.env.example`](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.env.example) |
| Connection string check and `UseNpgsql` | [`Program.cs` L50–57](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L50-L57) |
| Kubernetes migrate-only mode | [`Program.cs` L84–93](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L84-L93) |
| Development startup: delete, migrate, seed | [`Program.cs` L96–107](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L96-L107) |
| Docker startup: migrate without wiping | [`Program.cs` L108–116](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L108-L116) |
| Reverse proxy: forwarded headers, HTTPS redirect | [`Program.cs` L118–128](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Server/Program.cs#L118-L128) |
| Seed split into static and demo data | [`DbSeeder.cs` L20–39](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/src/Rise.Persistence/DbSeeder.cs#L20-L39), commit [`bd39747`](https://github.com/emiledeloof/rise-dev-group-4/commit/bd39747) |
| Integration tests on real Postgres | [`PostgresFixture.cs` L13–54](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/tests/Rise.Services.IntegrationTests/Infrastructure/PostgresFixture.cs#L13-L54) |
| Production image | [`Dockerfile` L4–35](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/Dockerfile#L4-L35) |
| Local test deployment environment | [`docker-compose.local.yml` L36–44](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/docker-compose.local.yml#L36-L44) |
| Kubernetes pods: secret, no migrations | [`deployment.yaml` L40–46](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.config/base/deployment.yaml#L40-L46) |
| Kubernetes migrate Job | [`migrate-job.yaml` L25–30](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.config/base/migrate-job.yaml#L25-L30) |
| CI: format check and tests | [`ci.yaml` L67–85](https://github.com/emiledeloof/rise-dev-group-4/blob/2d42504a31ccbaab9fd3c7dd04108e8a0feda5f6/.github/workflows/ci.yaml#L67-L85) |
