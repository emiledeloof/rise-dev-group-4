# Persistence layer

Rise stores its data in **PostgreSQL** and talks to it through **Entity Framework Core** (EF Core) with the Npgsql provider. This page explains how the database connection is configured, how the schema is built from the C# entities, how migrations reach each environment and which conventions every entity follows.

| Section | What you will find |
| --- | --- |
| [1. Overview](#1-overview) | The projects involved and how a query reaches the database |
| [2. Database connection](#2-database-connection) | Where the connection string comes from in each environment |
| [3. The DbContext](#3-the-dbcontext) | `ApplicationDbContext` and the global conventions |
| [4. Entity configurations](#4-entity-configurations) | Mapping an entity to a table |
| [5. Timestamps and soft delete](#5-timestamps-and-soft-delete) | The save trigger |
| [6. Concurrency](#6-concurrency) | How a double submit is caught |
| [7. Migration strategy](#7-migration-strategy) | Creating migrations and how they are applied per environment |
| [8. Seeding](#8-seeding) | Static data and demo data |
| [9. PostgreSQL specifics](#9-postgresql-specifics) | UTC dates and case-sensitive strings |
| [10. Rules for developers](#10-rules-for-developers) | Checklist for a schema change |

> Code links point to a fixed commit, so the line numbers stay correct when the files change later.

---

## 1. Overview

| Project | Role in persistence |
| --- | --- |
| `Rise.Domain` | The entities (`Room`, `Booking`, …). No EF reference, the domain does not know it is stored. No seed data either. |
| `Rise.Persistence` | `ApplicationDbContext`, one configuration class per entity, the migrations, the save trigger, the `DbSeeder` and its seed data (`Seeding/`). |
| `Rise.Services` | Uses `ApplicationDbContext` directly in the service implementations. There is **deliberately no repository layer**: a `DbSet` already is a repository and the `DbContext` is the unit of work. |
| `Rise.Server` | Composition root: registers the `DbContext` with the connection string and decides at startup whether to migrate and seed. |

```mermaid
flowchart LR
    Endpoint[FastEndpoint] --> Service[Service in Rise.Services]
    Service -->|LINQ| Ctx[ApplicationDbContext]
    Ctx -->|BeforeSave| Trigger[EntityBeforeSaveTrigger]
    Ctx -->|Npgsql| DB[(PostgreSQL)]
```

The packages are in [`Rise.Persistence.csproj`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/Rise.Persistence.csproj): `Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore` (the Identity tables live in the same database) and `EntityFrameworkCore.Triggered`.

---

## 2. Database connection

The app reads one connection string, `ConnectionStrings:DatabaseConnection`. **No password is committed**: [`appsettings.json`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Server/appsettings.json#L2-L4) only holds an empty placeholder, which every environment overrides.

| Environment | Where the value comes from | Value |
| --- | --- | --- |
| Development | .NET **User Secrets** of `Rise.Server` ([`UserSecretsId`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Server/Rise.Server.csproj#L7)) | `Host=localhost;Port=5433;Database=rise;Username=rise;Password=<.env password>` |
| Local Docker test | Env var in [`docker-compose.local.yml`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/docker-compose.local.yml#L38) | `Host=db;Port=5432;...` (the compose service name) |
| Staging / production | Env var from the Kubernetes secret `rise-secrets` (see [`.config/README.md`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/.config/README.md#L169)) | `Host=10.11.2.113;Port=5432;Database=devops(-test);...` |

ASP.NET Core maps `__` in an environment variable to `:`, so `ConnectionStrings__DatabaseConnection` overrides `ConnectionStrings:DatabaseConnection`.

### Set it up for development

```bash
cp .env.example .env          # set POSTGRES_PASSWORD, docker compose refuses to start without it
docker compose up -d          # PostgreSQL 17 on localhost:5433
cd src/Rise.Server
dotnet user-secrets set "ConnectionStrings:DatabaseConnection" "Host=localhost;Port=5433;Database=rise;Username=rise;Password=<POSTGRES_PASSWORD>"
```

The database container is defined in [`docker-compose.yml`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/docker-compose.yml#L7-L23). Postgres only applies the password when the volume is created the first time: after changing it, run `docker compose down -v`. The optional pgAdmin GUI starts with `docker compose --profile tools up -d` on http://localhost:5050.

### Registration in the server

[`Program.cs`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Server/Program.cs#L53-L71) registers the context:

```csharp
.Services.AddDbContext<ApplicationDbContext>(o =>
{
    var connectionString = builder.Configuration.GetConnectionString("DatabaseConnection");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException("Connection string 'DatabaseConnection' not found. ...");
    o.UseNpgsql(connectionString);
    o.EnableDetailedErrors();
    if (builder.Environment.IsDevelopment())
        o.EnableSensitiveDataLogging(); // parameter values in the logs, development only
    o.UseTriggers(options => options.AddTrigger<EntityBeforeSaveTrigger>());
})
```

- A missing connection string **fails fast** with a message that tells you exactly which command to run, instead of a vague Npgsql error at the first query.
- `EnableSensitiveDataLogging` writes query parameters (guest names, emails) to the log. That is why it is only on in Development.
- `UseTriggers` hooks in the save trigger from [section 5](#5-timestamps-and-soft-delete).

---

## 3. The DbContext

[`ApplicationDbContext`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/ApplicationDbContext.cs) inherits `IdentityDbContext<IdentityUser>`, so the ASP.NET Identity tables (`AspNetUsers`, `AspNetRoles`, …) and our own tables share one database and one migration history. Every aggregate gets a `DbSet`:

```csharp
public DbSet<Room> Rooms => Set<Room>();
public DbSet<Booking> Bookings => Set<Booking>();
```

Two global conventions apply to every property ([`ConfigureConventions`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/ApplicationDbContext.cs#L44-L52)):

| Type | Default | Why |
| --- | --- | --- |
| `string` | max length 4000 | No unbounded `text` columns by accident. Set a smaller length in the entity configuration where it makes sense (e.g. names 250). |
| `decimal` | precision (18,2) | Money always has two decimals. Override it where needed, e.g. VAT percentages use (5,2). |

[`OnModelCreating`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/ApplicationDbContext.cs#L54-L59) calls `ApplyConfigurationsFromAssembly`, so a new configuration class is picked up without registering it anywhere.

---

## 4. Entity configurations

Every entity inherits `Entity` from the domain (int `Id`, `CreatedAt`, `UpdatedAt`, `IsDeleted`). Its mapping lives in `Rise.Persistence/Configurations/<Feature>/<Entity>Configuration.cs` and inherits [`EntityConfiguration<T>`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/Configurations/EntityConfiguration.cs), which sets what all tables share:

- The table name is the **singular class name** (`Room`, not `Rooms`).
- `CreatedAt` and `UpdatedAt` default to `CURRENT_TIMESTAMP`, so rows inserted with raw SQL are filled in as well.
- `IsDeleted` defaults to `false`.

A concrete configuration calls `base.Configure` first and then adds its own rules. Example, [`RoomConfiguration`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/Configurations/Rooms/RoomConfiguration.cs):

```csharp
internal class RoomConfiguration : EntityConfiguration<Room>
{
    public override void Configure(EntityTypeBuilder<Room> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.RoomNumber).IsRequired().HasMaxLength(20);
        // unique only among rooms that are not deleted, a deleted room frees its number
        builder.HasIndex(x => x.RoomNumber).IsUnique().HasFilter("\"IsDeleted\" = false");

        builder.HasOne(x => x.RoomType).WithMany().IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
```

Patterns used in the project:

| Pattern | Example | Explanation |
| --- | --- | --- |
| Filtered unique index | [`RoomConfiguration`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/Configurations/Rooms/RoomConfiguration.cs#L17), [`PromotionCodeConfiguration`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/Configurations/Promotions/PromotionCodeConfiguration.cs#L16-L18) | Because of soft delete, a deleted row still exists. The filter makes the value unique only among active rows, so a deleted room number or promotion code can be reused. |
| Value object as owned type | [`GuestConfiguration`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/Configurations/Guests/GuestConfiguration.cs#L22-L28) | `GuestAddress` has no table of its own; `OwnsOne` stores its fields as columns of `Guest`. |
| Enum as text | [`BookingConfiguration`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/Configurations/Bookings/BookingConfiguration.cs#L35-L39) | `HasConversion<string>()` stores `"Stripe"` instead of `0`, so rows stay readable in pgAdmin and reordering the enum cannot corrupt data. |
| Indexes for queries | [`BookingConfiguration`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/Configurations/Bookings/BookingConfiguration.cs#L44-L47) | An index on `(CheckIn, CheckOut)` for the availability search and on `CheckOut` for the overviews. |
| `DeleteBehavior.Restrict` | `RoomConfiguration` | A room type still used by a room can never be removed together with it. |

---

## 5. Timestamps and soft delete

[`EntityBeforeSaveTrigger`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/Triggers/EntityBeforeSaveTrigger.cs) runs on every `SaveChanges` for every `Entity`. It is a trigger in C# (library [EntityFrameworkCore.Triggered](https://github.com/koenbeuk/EntityFrameworkCore.Triggered)), not in the database, so it works with any provider.

| Change | What the trigger does |
| --- | --- |
| Added | sets `CreatedAt` and `UpdatedAt` to `DateTime.UtcNow` |
| Modified | sets `UpdatedAt` |
| Deleted | sets `IsDeleted = true`, `UpdatedAt`, and changes the state to **Modified**: the row is updated, never removed |

```csharp
case ChangeType.Deleted:
    entity.IsDeleted = true;
    entity.UpdatedAt = currentTime;
    dbContext.Entry(entity).State = EntityState.Modified;
    break;
```

So a service simply calls `dbContext.Rooms.Remove(room)` and the data is kept (needed for example for bookings and bills that must be stored for 10 years).

> There is **no global query filter** on `IsDeleted` yet. Every query that should skip deleted rows has to add `Where(x => !x.IsDeleted)` itself.

Never set `CreatedAt`, `UpdatedAt` or `IsDeleted` manually, the trigger owns them.

---

## 6. Concurrency

Some actions must not happen twice, for example cancelling a room or recording a refund when an admin double clicks or two admins work at the same time. [`BookingRoomConfiguration`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/Configurations/Bookings/BookingRoomConfiguration.cs#L20-L28) marks these columns as concurrency tokens:

```csharp
builder.Property(x => x.CancelledAt).IsConcurrencyToken();
builder.Property(x => x.RefundAmount).IsConcurrencyToken();
builder.Property(x => x.RefundPaidOn).IsConcurrencyToken();
```

EF then adds the old value to the `WHERE` of the `UPDATE`. If another request changed it in between, no row matches and EF throws `DbUpdateConcurrencyException`. The service turns that into a `409 Conflict` ([`BookingService`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Services/Bookings/BookingService.cs#L865-L873)):

```csharp
try
{
    await dbContext.SaveChangesAsync(ctx);
}
catch (DbUpdateConcurrencyException)
{
    return Result.Conflict($"A room of booking {booking.BookingNumber} was cancelled in the meantime, please reload the booking.");
}
```

---

## 7. Migration strategy

The schema is **code first**: the entities and configurations are the source of truth, and EF Core generates a migration for every change. All migrations are in [`src/Rise.Persistence/Migrations`](https://github.com/emiledeloof/rise-dev-group-4/tree/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/Migrations) and are committed together with the code change that needs them. `ApplicationDbContextModelSnapshot.cs` is the model EF compares against to find what changed.

### 7.1 Create a migration

Requires the database to run (`docker compose up -d`) and `dotnet tool install --global dotnet-ef`. From `src/`:

```bash
dotnet ef migrations add AddRoomClosure --startup-project Rise.Server --project Rise.Persistence
```

- `--project Rise.Persistence`: where the migration file is written.
- `--startup-project Rise.Server`: where EF reads the configuration (the connection string from the User Secrets) and the `DbContext` registration.

Name the migration after **what** changes (`AddPromotionCodes`, `RoomNumberUniqueAmongActiveRooms`), not after the ticket. Always read the generated `Up` and `Down` before committing: EF sometimes generates a drop + add where a rename was meant, which loses data.

When existing rows need new values, add SQL to the migration. Example, [`EraseGuestPersonalData`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/Migrations/20261127085447_EraseGuestPersonalData.cs#L48-L60) adds the billed-name columns and fills them for bills that were already settled:

```csharp
// the bills settled before this version get their copy of the guest now
migrationBuilder.Sql("""
    UPDATE "Booking" AS b
    SET "BilledName" = g."Name", ...
    FROM "Guest" AS g
    WHERE b."GuestId" = g."Id" AND b."SettledAt" IS NOT NULL;
    """);
```

To undo a migration that is **not pushed yet**: `dotnet ef migrations remove --startup-project Rise.Server --project Rise.Persistence`. Once a migration is on `main` it may already be applied on staging, so fix it with a new migration instead.

### 7.2 How migrations are applied

The same image decides at startup what to do, based on the environment and three settings. The logic is in [`Program.cs`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Server/Program.cs#L120-L152).

| Environment | Setting | What happens on startup |
| --- | --- | --- |
| Development | (environment is `Development`) | `EnsureDeleted` → `Migrate` → seed static **and** demo data. Every run starts with a fresh database. |
| Local Docker test, `docker-compose.prod.yml` | `Database__MigrateOnStartup=true` | `Migrate` on the existing data, seed static data if `Database__Seed=true`. Nothing is deleted. |
| Staging / production (Kubernetes) | `Database__MigrateOnly=true` in the `rise-migrate` Job | The Job migrates (and seeds if enabled) and exits. The app pods have `MigrateOnStartup=false` and never touch the schema. |

```mermaid
flowchart TD
    Start([App starts]) --> Q1{Database:MigrateOnly?}
    Q1 -->|yes| J[Migrate + optional seed, then exit]
    Q1 -->|no| Q2{Development?}
    Q2 -->|yes| D[EnsureDeleted, Migrate, seed with demo data]
    Q2 -->|no| Q3{Database:MigrateOnStartup?}
    Q3 -->|yes| M[Migrate, optional static seed]
    Q3 -->|no| S[Serve requests]
    D --> S
    M --> S
```

`Migrate` creates the database if it does not exist, reads the `__EFMigrationsHistory` table and only applies the migrations that are missing. Running it twice does nothing the second time.

### 7.3 Why a separate Job in Kubernetes

Production runs 3 pods. If each pod migrated on startup, three processes would try to change the schema at the same time. Instead the [`rise-migrate` Job](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/.config/base/migrate-job.yaml) runs once per Argo CD sync as a **PreSync hook**, with the new image and the same secrets:

```
Argo CD sync ──▶ PreSync: Job rise-migrate (new image, Database__MigrateOnly=true)
                   ├─ fails    ─▶ sync stops, the old pods keep running
                   └─ succeeds ─▶ Deployment rolls out the new image
```

A failing migration therefore never leaves a new version running on an old schema. The Job has a 10 minute limit (`activeDeadlineSeconds: 600`). Details are in [`.config/base/README.md`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/.config/base/README.md#L187-L213).

### 7.4 Backward-compatible migrations (expand/contract)

The Job migrates **before** the rolling update, so for a short time the **old** pods run on the **new** schema. A migration must therefore not break the previous version:

1. **Expand**: add new tables and nullable columns (or columns with a default). The old code ignores them.
2. Release the code that uses the new columns.
3. **Contract**: drop the old columns in a later release, when no running version uses them.

A change that cannot be made compatible (e.g. a rename the old code still reads) is deployed with planned maintenance: scale to 0 in one commit, deploy the new version in the next.

### 7.5 Rollback and backups

Migrations are **not** rolled back automatically. Rolling back production only changes the image; the newer schema stays. Before every production release the `uat` pipeline makes a database backup on the database server, labelled `pre-deploy-<version>` ([`uat.yaml`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/.github/workflows/uat.yaml#L75-L91)). If a migration broke data, that backup is restored. This is one more reason for expand/contract: an old image keeps working on the newer schema.

To test a migration against existing data before merging, see [DEPLOYMENT.md](DEPLOYMENT.md): run `docker-compose.local.yml` on the previous release, then again on your branch without `down -v`.

---

## 8. Seeding

[`DbSeeder`](https://github.com/emiledeloof/rise-dev-group-4/blob/b3e8d3367a0265a98f9fc4df2383fa920a69b916/src/Rise.Persistence/DbSeeder.cs#L27-L43) fills the database after the migrations:

```csharp
public async Task SeedAsync(bool includeDemoData)
{
    // static data: roles, admin, the real rooms, the extra services and the email templates
    await RolesAsync();
    await UsersAsync();
    await AdminsAsync();
    await RoomsAsync();
    await ExtraServicesAsync();
    await EmailTemplatesAsync();

    if (!includeDemoData)
        return;

    // demo data for development only
    await GuestsAsync();
    await BookingsAsync();
}
```

- **Static data** is what the customer needs from day one. It is seeded wherever `Database:Seed` is true.
- **Demo data** (fake guests and bookings) is only added in Development.
- Each step first checks whether data exists (`if (dbContext.Rooms.Any()) return;`), so seeding an existing database is safe and never duplicates rows.
- The admin login comes from `Database:Admin:Email` / `Password`. It is only set in `appsettings.Development.json`; other environments that seed must supply it, otherwise the seeder stops with an error instead of creating an admin with a default password.

### Where the seed data lives

Default data the seeder adds lives in `src/Rise.Persistence/Seeding/` (namespace `Rise.Persistence.Seeding`, the email templates in `Rise.Persistence.Seeding.EmailTemplates`), **never in `Rise.Domain`**. The domain only holds entities and their invariants; texts and default rows are not business rules.

| File | Content | Also used by |
| --- | --- | --- |
| `Seeding/EmailTemplates/DefaultEmailTemplates*.cs` | The email templates, English in `DefaultEmailTemplates.cs`, one partial file per other language | `StoredEmailTemplateRenderer` falls back to it when a template is missing in the database |
| `Seeding/DefaultContentEntries.cs` | The editable pages and fields with their default English text or image | `ContentService` reads it as the page catalog |
| `Seeding/DefaultContentTranslations.cs` | The shipped translations of those default texts | — |

- New default data (another email template, a new page field, …) goes into this folder and gets a step in `DbSeeder`. Entities are still created through their constructors, so the domain invariants apply to seed data as well.
- `Rise.Services` references `Rise.Persistence`, so services can read this data; `Rise.Domain` and `Rise.Shared` cannot and must not.
- Tests for the seed data live in `tests/Rise.Services.Tests/Seeding` (and `Email/EmailTemplateSeedShould`), not in `Rise.Domain.Tests`.

---

## 9. PostgreSQL specifics

| Topic | Rule |
| --- | --- |
| Dates | `DateTime` maps to `timestamp with time zone`. Npgsql only accepts `DateTimeKind.Utc`: use `DateTime.UtcNow` and convert to local time in the UI. A `Local` or `Unspecified` value throws on save. |
| String comparison | `==` and `Contains` are **case-sensitive** in PostgreSQL. For a search, compare lowercased values (`x.Name.ToLower().Contains(term.ToLower())`) or use `EF.Functions.ILike`. |
| Quoted names | Tables and columns are PascalCase, so raw SQL must quote them: `"Booking"."GuestId"` (see the filter `"\"IsDeleted\" = false"`). |
| Raw SQL defaults | `CURRENT_TIMESTAMP` in `EntityConfiguration` is standard SQL; check it when switching provider. |

---

## 10. Rules for developers

When you change the model:

- [ ] Entity inherits `Entity`, configuration inherits `EntityConfiguration<T>` and calls `base.Configure`.
- [ ] Add the `DbSet` to `ApplicationDbContext` for a new aggregate.
- [ ] Give strings a realistic `HasMaxLength` and check decimal precision.
- [ ] Unique index on a soft-deletable entity? Add `HasFilter("\"IsDeleted\" = false")`.
- [ ] Create the migration, read `Up` and `Down`, commit it with the code change.
- [ ] The migration is backward compatible with the version currently in production (expand/contract).
- [ ] Existing rows that need a value get it in the migration (`migrationBuilder.Sql` or a default).
- [ ] Only UTC `DateTime` values; never set `CreatedAt`, `UpdatedAt` or `IsDeleted` yourself.
- [ ] Queries filter `!x.IsDeleted` where deleted rows must not show up.
- [ ] Run the app once (`dotnet watch`) so the fresh database is migrated and seeded without errors.
