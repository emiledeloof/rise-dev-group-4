# Developer setup

> Portfolio question 13: *Explain your developer setup. How do you spin up the database (for dev/testing), what is the difference compared to the production environment? Explain the configuration files.*

## In short

- The app runs **natively** with `dotnet watch`. Only the database runs in **Docker**.
- Development uses a **throw-away database**: on every start it is deleted, migrated and seeded with demo data.
- Production runs the same code as a **Docker image** in **Kubernetes**. It gets all its settings and secrets from **environment variables**, and migrations run in a separate **Job**.
- **No secret is committed.** Locally, secrets live in a git-ignored `.env` file and in .NET User Secrets. In the cluster they live in a Kubernetes Secret.

## 1. Environments at a glance

| | Development | Local test deployment | Staging / Production |
|---|---|---|---|
| How the app runs | `dotnet watch` on the host | Production Docker image | Same image, 3 pods in k3s |
| `ASPNETCORE_ENVIRONMENT` | `Development` (`launchSettings.json`) | `Production` | `Production` (set in the `Dockerfile`) |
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

How [`docker-compose.yml`](../docker-compose.yml) is set up:
- It uses **`postgres:17-alpine`**, the same engine and version as production and the integration tests. Behaviour that only exists in Postgres shows up locally: case-sensitive string comparisons, and `timestamp with time zone` accepting only UTC.
- It runs on **port 5433** instead of 5432, so it doesn't clash with a Postgres already installed on the laptop.
- `POSTGRES_PASSWORD` uses the `:?` syntax, so **compose refuses to start without a password**. No default password can end up in git by accident.
- A **healthcheck** (`pg_isready`) runs, and pgAdmin waits for it.
- **pgAdmin** sits behind a compose *profile* (`tools`), so it only starts when you ask for it. The server is pre-registered via [`docker/pgadmin/servers.json`](../docker/pgadmin/servers.json), and a small entrypoint writes the password into a `pgpass` file, so you never have to type it.
- Data lives in the named volume `rise-db-data`. `docker compose down -v` deletes it. That is needed after changing the password, because Postgres only applies it when the volume is first created.

### What happens when the server starts in Development
See [`src/Rise.Server/Program.cs`](../src/Rise.Server/Program.cs):

```csharp
if (app.Environment.IsDevelopment())
{
    dbContext.Database.EnsureDeleted();  // fresh database on every run
    dbContext.Database.Migrate();        // apply all EF Core migrations
    await dbSeeder.SeedAsync(includeDemoData: true);
}
```

Every developer and every run starts from the **same known state**. A broken migration fails immediately on startup. You never have to think about leftover test data.

[`DbSeeder`](../src/Rise.Persistence/DbSeeder.cs) is split into two parts:
- **Static data** (all environments): the Administrator role, the admin user, the 3 real rooms with room types, rates, photos, bed configurations and amenities in 6 languages, and the extra services.
- **Demo data** (Development only): 3 guests and 7 bookings that cover the interesting cases: paid, open, deposit plus remainder, bill lines with a cash payment, fully cancelled and refunded, and partly cancelled with the refund still pending.

Every step checks whether its table is already filled, so running the seeder again on an existing database is safe.

## 3. Databases for testing

| Test project | Database | Why |
|---|---|---|
| `Rise.Domain.Tests` | none | Pure domain logic |
| `Rise.Services.Tests` | EF Core **InMemory** provider | Very fast, no Docker needed, good for service logic |
| `Rise.Services.IntegrationTests` | **Real PostgreSQL via Testcontainers** | Catches what InMemory can't: real SQL, constraints, case-sensitivity, UTC timestamps, migrations |
| `Rise.Client.Tests` | none (bUnit + fake services) | UI components only |

[`PostgresFixture`](../tests/Rise.Services.IntegrationTests/Infrastructure/PostgresFixture.cs) starts **one** `postgres:17-alpine` container for the whole test run. It applies the **real migrations**, not `EnsureCreated`, so a broken migration also breaks the tests. Between tests, **Respawn** empties all tables except `__EFMigrationsHistory`. That is much faster than creating a new database per test. The only requirement is that Docker runs. CI runs all four projects with `dotnet test` and also checks `dotnet format` and the build with strict code analysis ([`.github/workflows/ci.yaml`](../.github/workflows/ci.yaml)).

## 4. Local test deployment (production-like on the laptop)

```bash
docker compose -f docker-compose.local.yml up -d --build    # http://localhost:8080
docker compose -f docker-compose.local.yml down -v          # stop and wipe its database
```

This builds the **real production image** from the [`Dockerfile`](../Dockerfile) and starts it with its **own** Postgres container. It runs next to the dev database without touching it. Use it to check things that only differ in production before pushing: `Production` environment, plain HTTP behind a proxy (`UseHttpsRedirection=false`), migrations without wiping data, and the non-root container user. Details: [`docs/DEPLOYMENT.md`](DEPLOYMENT.md).

## 5. Differences compared to production

| Topic | Development | Production |
|---|---|---|
| Database lifetime | Deleted on every start | Persistent; backed up before each release (`uat.yaml`) |
| Who migrates | The app itself on startup | A dedicated Kubernetes Job (`.config/base/migrate-job.yaml`) before the new pods start. Three replicas never run the same migration at once |
| Seed | Static + demo data | Static data only, opt-in with `Database__Seed`, so the customer can start right away without fake bookings |
| Secrets | `.env` + User Secrets on the developer's machine | Kubernetes Secret `rise-secrets`, injected as environment variables (`envFrom`) |
| HTTPS | Kestrel with the dev certificate on :5001 | TLS terminated at the Traefik ingress. The container listens on HTTP :8080 and reads `X-Forwarded-*` |
| Logging | Console at `Information` + `Logs/` files | Console at `Warning`, a per-pod log volume, optionally Grafana Loki (`Loki__Url`) |
| Stripe | Test keys from User Secrets + `stripe listen` | Keys from the secret, real webhook endpoint |
| Deployment | — | Push to `main` → `staging.yaml` builds the image → Argo CD syncs `overlays/staging`. Tag `vX.Y.Z` → `uat.yaml` → `release` branch → `overlays/production` |

What stays **the same** everywhere: the code, the Postgres engine (17), the migrations, and the configuration *keys*. Only the values differ per environment.

## 6. Configuration files

.NET builds the configuration from several layers. **Later layers override earlier ones**:

```
appsettings.json → appsettings.{Environment}.json → User Secrets (Development only) → environment variables
```

An environment variable uses `__` as the section separator, so `Database__Seed=true` overrides `"Database": { "Seed": ... }`.

| File | Committed | Purpose |
|---|---|---|
| [`src/Rise.Server/appsettings.json`](../src/Rise.Server/appsettings.json) | yes | Base config for all environments: an **empty** `DatabaseConnection` placeholder, `Database:MigrateOnStartup` / `Database:Seed` (both `false`), Serilog sinks and levels, Stripe currency and redirect URLs, `Loki:Url` |
| [`src/Rise.Server/appsettings.Development.json`](../src/Rise.Server/appsettings.Development.json) | yes | Only the differences for Development, e.g. more verbose console logging |
| [`src/Rise.Server/Properties/launchSettings.json`](../src/Rise.Server/Properties/launchSettings.json) | yes | `dotnet run` / `watch` profile: URL `https://localhost:5001` and `ASPNETCORE_ENVIRONMENT=Development` |
| User Secrets (`%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`) | **no**, outside the repo | Developer's connection string and Stripe test keys. Bound to the project via `UserSecretsId` in `Rise.Server.csproj` |
| [`.env.example`](../.env.example) → `.env` | example yes, `.env` **no** | Values for the compose files: Postgres DB, user, password and port, and for the Docker deployments `APP_PORT`, `APP_SEED`, Stripe keys |
| [`docker-compose.yml`](../docker-compose.yml) | yes | Dev infrastructure: Postgres + optional pgAdmin |
| [`docker-compose.local.yml`](../docker-compose.local.yml) | yes | Production image + own DB on the laptop, sets the `Database__*` / `Stripe__*` environment variables |
| [`docker-compose.prod.yml`](../docker-compose.prod.yml) | yes | Preparation for a Docker-only server deployment. Every Stripe value is *required* (`:?`), seeding is off by default |
| [`Dockerfile`](../Dockerfile) | yes | Multi-stage build (SDK → slim ASP.NET runtime). It restores first for layer caching, then sets `Production`, port 8080, `UseHttpsRedirection=false` and a non-root user |
| [`.config/base`](../.config/base) + [`.config/overlays/{staging,production}`](../.config/overlays) | yes | Kubernetes manifests (Kustomize). The base sets `Database__MigrateOnStartup=false` in the pods and `Database__MigrateOnly=true` in the Job. The overlays set the namespace, the image tag and the ingress host. Secrets come from `rise-secrets`, which is not in git |

The most important flags in the code:

| Key | Effect |
|---|---|
| `ConnectionStrings:DatabaseConnection` | PostgreSQL connection (`UseNpgsql` in `Program.cs`) |
| `Database:MigrateOnStartup` | Outside Development: migrate on startup without deleting data |
| `Database:MigrateOnly` | Migrate (and optionally seed), then **exit**. Used by the Kubernetes Job |
| `Database:Seed` | Outside Development: run the static part of `DbSeeder` |
| `UseHttpsRedirection` | `false` behind the reverse proxy |
| `Stripe:*`, `Loki:Url` | External services |

## 7. Links to the code

- Dev database: [`docker-compose.yml`](https://github.com/emiledeloof/rise-dev-group-4/blob/main/docker-compose.yml) and [`.env.example`](https://github.com/emiledeloof/rise-dev-group-4/blob/main/.env.example)
- Startup logic (Development vs. MigrateOnStartup vs. MigrateOnly): [`src/Rise.Server/Program.cs`](https://github.com/emiledeloof/rise-dev-group-4/blob/main/src/Rise.Server/Program.cs)
- Seeder split into static and demo data: commit [`bd39747`](https://github.com/emiledeloof/rise-dev-group-4/commit/bd39747) on branch `feat/RI2627G12-779-seeddata-optimization`
- Integration tests on real Postgres: [`PostgresFixture.cs`](https://github.com/emiledeloof/rise-dev-group-4/blob/main/tests/Rise.Services.IntegrationTests/Infrastructure/PostgresFixture.cs)
- Production image: [`Dockerfile`](https://github.com/emiledeloof/rise-dev-group-4/blob/main/Dockerfile)
- Kubernetes migrate Job: [`.config/base/migrate-job.yaml`](https://github.com/emiledeloof/rise-dev-group-4/blob/main/.config/base/migrate-job.yaml)
