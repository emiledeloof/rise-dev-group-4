# Separation of concerns between the layers

This page shows how the solution keeps each layer to its own job. The main rule is that **the presentation layer (Blazor client) has no link to the data layer (EF Core / PostgreSQL)**. The client only knows the contracts in `Rise.Shared` and talks to the server over HTTP.

All links point to commit [`f2d39d2`](https://github.com/emiledeloof/rise-dev-group-4/tree/f2d39d21a9f41e908965a7bdf460eb330b27ce4f), so the line numbers stay correct when the code changes later.

## 1. The layers and their references

```
            Rise.Client (Blazor WASM, presentation)
                 │
                 ▼
            Rise.Shared (contracts: interfaces, DTOs, requests, validators)
              ▲        ▲
              │        │
   Rise.Services      Rise.Server (FastEndpoints host, composition root)
     │      │             │
     ▼      ▼             ▼ (references every project to wire them together)
 Rise.Persistence ──► Rise.Domain (entities + business rules)
```

| Project | Job | References | Link |
| --- | --- | --- | --- |
| `Rise.Domain` | Entities and their invariants. No EF Core, no ASP.NET, no seed data. | Only GuardClauses, Ardalis.Result and Serilog | [Rise.Domain.csproj#L16-L18](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Domain/Rise.Domain.csproj#L16-L18) |
| `Rise.Shared` | Contracts used by client **and** server: service interfaces, DTOs, requests and validators. | No project reference at all, so it never sees Domain or Persistence | [Rise.Shared.csproj#L15-L17](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Shared/Rise.Shared.csproj#L15-L17) |
| `Rise.Persistence` | `ApplicationDbContext`, entity configurations, migrations, triggers and the `DbSeeder` with its seed data (`Seeding/`, see [PERSISTENCE.md](PERSISTENCE.md#where-the-seed-data-lives)). | Domain | [Rise.Persistence.csproj#L16](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Persistence/Rise.Persistence.csproj#L16) |
| `Rise.Services` | Use cases: implements the Shared interfaces with the DbContext and the domain entities. | Domain, Persistence, Shared | [Rise.Services.csproj#L15-L17](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Services/Rise.Services.csproj#L15-L17) |
| `Rise.Server` | HTTP endpoints and composition root (dependency injection). It also hosts the client files. | All projects | [Rise.Server.csproj#L35-L38](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Server/Rise.Server.csproj#L35-L38) |
| `Rise.Client` | Presentation: Razor pages and HTTP implementations of the Shared interfaces. | **Only `Rise.Shared`** | [Rise.Client.csproj#L25](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rise.Client.csproj#L25) |

These are project references, so the compiler enforces the rule. A Razor page cannot use `ApplicationDbContext` or a domain entity, because those types do not exist in the client's build. The client's package list ([Rise.Client.csproj#L10-L16](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rise.Client.csproj#L10-L16)) has no EF Core or Npgsql package either.

## 2. One feature through all layers: "Create a room"

The admin "Manage rooms" page adds a new physical room. Following this request from the button to the database shows what each layer does.

### 2.1 Shared: the contract

- **Interface** [IRoomAdminService.cs#L4-L11](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Shared/Rooms/IRoomAdminService.cs#L4-L11): the client and the server both implement this interface. It returns `Result<int>`, so no layer has to throw exceptions or know about HTTP status codes.
- **Request + validator** [Create.cs#L6-L33](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Shared/Rooms/Create.cs#L6-L33): `RoomRequest.Create` is a plain DTO and not the `Room` entity. Its FluentValidation `Validator` is written once and used in two places: the client form for instant feedback, and the server before the endpoint runs.

### 2.2 Client: the presentation layer

- **Page** [ManageRooms.razor.cs#L34](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/ManageRooms.razor.cs#L34): the page injects the **interface** `IRoomAdminService` and does not know how it is implemented.
- **Calling it** [ManageRooms.razor.cs#L104-L128](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/ManageRooms.razor.cs#L104-L128): the page only deals with UI state (saving flag, error message, highlighted row) and reads `result.IsSuccess` / `result.Errors`.
- **Validation in the form** [ManageRooms.razor#L76-L77](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/ManageRooms.razor#L76-L77): `<FluentValidationValidator />` picks up the shared validator.
- **HTTP implementation** [Client/Rooms/RoomAdminService.cs#L8-L26](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/RoomAdminService.cs#L8-L26): the client's version of `IRoomAdminService` only sends `POST /api/admin/rooms`. This is the **only** way from the presentation layer to the data: an HTTP call to the API.
- **Reading the answer** [ResultReader.cs#L11-L32](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Common/ResultReader.cs#L11-L32): one helper turns the HTTP response back into a `Result<T>` for all client services. Pages never handle status codes themselves.
- **Registration** [Client/Program.cs#L139-L143](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Program.cs#L139-L143): in the browser, the interface is bound to the HTTP implementation, with the auth cookie handler for admin endpoints.

### 2.3 Server: the endpoint (HTTP only)

- [AdminCreate.cs#L7-L19](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Server/Endpoints/Rooms/AdminCreate.cs#L7-L19): the endpoint holds the route (`Post`), the access rule (`Roles(AppRoles.Administrator)`) and a one-line delegation to the service. It contains **no business logic and no database code**.
- **Validators from Shared** [Server/Program.cs#L73](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Server/Program.cs#L73): FastEndpoints loads the validators from the `Rise.Shared` assembly, so invalid requests are rejected with a 400 before the service is called.
- **Result → HTTP status** [GlobalResponseSender.cs#L17-L54](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Server/Processors/GlobalResponseSender.cs#L17-L54), enabled in [Server/Program.cs#L139-L141](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Server/Program.cs#L139-L141): one global post-processor maps `ResultStatus` to HTTP codes (`NotFound`→404, `Conflict`→409, …). Services say *what* happened, and only the web layer decides *how* to show it over HTTP.

### 2.4 Services: the use case

- [Services/Rooms/RoomAdminService.cs#L9-L57](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Services/Rooms/RoomAdminService.cs#L9-L57): the server's version of the same interface. It is the only layer that combines the DbContext, the domain entities and the Shared DTOs:
  - [L34-L38](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Services/Rooms/RoomAdminService.cs#L34-L38) loads the room type and returns `Result.NotFound` when it does not exist
  - [L44-L48](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Services/Rooms/RoomAdminService.cs#L44-L48) checks that the room number is unique and returns `Result.Conflict`
  - [L50-L56](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Services/Rooms/RoomAdminService.cs#L50-L56) creates the domain entity, saves it and returns only the new id. The entity never leaves the service.
- **Mapping entity → DTO** [L15-L26](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Services/Rooms/RoomAdminService.cs#L15-L26): queries project straight into `RoomAdminDto.Index`, so the client only gets the fields it needs and no EF-tracked object.
- **Registration** [ServiceCollectionExtensions.cs#L46](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Services/ServiceCollectionExtensions.cs#L46): on the server, the same interface is bound to the database implementation. It is wired up in [Server/Program.cs#L68](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Server/Program.cs#L68).

### 2.5 Domain: the business rules

- [Room.cs#L6-L36](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Domain/Rooms/Room.cs#L6-L36): the entity protects its own invariants with `Guard.Against` (no empty room number, a room always has a type). It has private setters and a private constructor for EF, and **no EF attributes**, so the domain does not depend on how it is stored.
- [Entity.cs#L6-L30](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Domain/Common/Entity.cs#L6-L30): the base class with `Id`, timestamps and the soft-delete flag.

### 2.6 Persistence: the data layer

- [ApplicationDbContext.cs#L23-L27](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Persistence/ApplicationDbContext.cs#L23-L27): the `DbSet<Room>`.
- [RoomConfiguration.cs#L10-L24](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Persistence/Configurations/Rooms/RoomConfiguration.cs#L10-L24): all storage details (max length, a unique index that ignores deleted rooms, delete behaviour) live here and not in the entity. The class is `internal`, so no other project can even see it. Configurations are found automatically with [ApplyConfigurationsFromAssembly](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Persistence/ApplicationDbContext.cs#L56).
- [EntityConfiguration.cs#L11-L29](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Persistence/Configurations/EntityConfiguration.cs#L11-L29): shared table rules for every entity.
- [EntityBeforeSaveTrigger.cs#L12-L35](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Persistence/Triggers/EntityBeforeSaveTrigger.cs#L12-L35): timestamps and soft delete are handled centrally at save time, so services never set `CreatedAt`, `UpdatedAt` or `IsDeleted` themselves.
- **Database provider** [Server/Program.cs#L46-L63](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Server/Program.cs#L46-L63): only the composition root knows that the database is PostgreSQL (`UseNpgsql`). Switching providers would not touch the domain, services or client.

## 3. One interface, two implementations

The Shared interface is the key to the separation. The same `IRoomAdminService` is implemented twice:

| Where | Implementation | What it does |
| --- | --- | --- |
| Browser (`Rise.Client`) | [Client/Rooms/RoomAdminService.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/RoomAdminService.cs#L8) | Sends an HTTP request to the API |
| Server (`Rise.Services`) | [Services/Rooms/RoomAdminService.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Services/Rooms/RoomAdminService.cs#L9) | Reads and writes the database |

The Razor page only depends on the interface, so it works the same no matter which implementation is behind it.

## 4. Cross-cutting concerns behind abstractions

The current user is needed in services, but services should not depend on ASP.NET's `HttpContext`.

- The abstraction lives in the service layer: [IIdentityContextProvider.cs#L10-L12](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Services/Identity/IIdentityContextProvider.cs#L10-L12) (`ISessionContextProvider`).
- The web-specific implementation lives in the server: [HttpContextIdentityProvider.cs#L12-L15](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Server/Identity/HttpContextIdentityProvider.cs#L12-L15), registered in [Server/Program.cs#L66](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Server/Program.cs#L66).

## 5. What the separation makes possible: testing each layer on its own

Because each layer only depends on abstractions or on the layer below it, each one can be tested without the others:

- **Client tests without a server**: [ManageRoomsShould.cs#L14-L23](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/tests/Rise.Client.Tests/Rooms/ManageRoomsShould.cs#L14-L23) renders the page with bUnit and replaces `IRoomAdminService` with an NSubstitute fake. No HTTP and no database are involved.
- **Service tests without HTTP**: [Services.Tests/RoomAdminServiceShould.cs#L56-L112](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/tests/Rise.Services.Tests/Rooms/RoomAdminServiceShould.cs#L56-L112) calls the service directly with an in-memory DbContext and checks the `Result` status (`Conflict`, `NotFound`, …). No endpoint and no browser are involved.

## Summary

| Rule | How it is enforced |
| --- | --- |
| Client has no access to the database | `Rise.Client` only references `Rise.Shared` (compiler-enforced) |
| Entities never reach the client | Services map to DTOs from `Rise.Shared` |
| Endpoints contain no business logic | Endpoints only set the route and roles, then call the service |
| Services do not know about HTTP | They return `Result.*`, and `GlobalResponseSender` maps it to status codes |
| Domain does not know about storage | No EF reference; storage details are in `internal` configurations in Persistence |
| Validation rules are written once | Validators in `Rise.Shared`, used by both the client form and FastEndpoints |
