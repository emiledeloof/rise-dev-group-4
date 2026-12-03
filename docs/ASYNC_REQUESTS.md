# Backend requests from the client are asynchronous

The Blazor WebAssembly client runs on the browser's single UI thread. If a call to the API blocked that thread, the whole page would freeze until the server answered. So **every request from the client to the backend is asynchronous**, from the Razor page down to the database query: each method returns a `Task`, and each caller `await`s it. Nowhere in the client does code block on a task with `.Result` or `.Wait()`.

All links point to commit [`f2d39d2`](https://github.com/emiledeloof/rise-dev-group-4/tree/f2d39d21a9f41e908965a7bdf460eb330b27ce4f), so the line numbers stay correct when the code changes later.

## 1. The contract is asynchronous

[IRoomService.cs#L8-L20](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Shared/Rooms/IRoomService.cs#L8-L20): every method of a Shared service interface returns `Task<Result<T>>` and takes an optional `CancellationToken`. The client and the server both implement these interfaces, so a synchronous implementation is impossible on either side: the async signature is part of the contract.

## 2. One request from start to end: "Open a room detail page"

### 2.1 The page loads its data asynchronously

- **Lifecycle method** [Detail.razor.cs#L94-L99](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/Detail.razor.cs#L94-L99): the page loads the room in `OnParametersSetAsync`, Blazor's async lifecycle method. Blazor renders the page once straight away and renders it again when the awaited task is done.
- **Awaiting the service** [Detail.razor.cs#L109-L123](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/Detail.razor.cs#L109-L123): `await RoomService.GetDetailAsync(RoomId)` frees the UI thread while the request is on its way. When the answer arrives, the page reads the `Result` and sets either the room or an error message.
- **Loading state** [Detail.razor.cs#L48-L49](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/Detail.razor.cs#L48-L49) and [Detail.razor#L9-L15](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/Detail.razor#L9-L15): while `_isLoading` is true, the first render shows a "loading" text. The guest sees the page right away instead of a frozen screen.

### 2.2 The client service sends the HTTP request asynchronously

- [Client/Rooms/RoomService.cs#L66-L69](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/RoomService.cs#L66-L69): the client implementation of `IRoomService` builds the URL `/api/rooms/{id}` and hands it to a shared helper.
- [Client/Rooms/RoomService.cs#L84-L96](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/RoomService.cs#L84-L96): three awaited steps, none of them blocks:
  - [L88](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/RoomService.cs#L88) reads the guest's language (`GetCurrentLanguageAsync`) for the `Accept-Language` header
  - [L89](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/RoomService.cs#L89) sends the request with `HttpClient.SendAsync`, which in the browser becomes a `fetch` call
  - [L95](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/RoomService.cs#L95) reads the JSON body with `ReadFromJsonAsync`
  - The `CancellationToken` from the caller is passed to both HTTP calls, so a cancelled request really stops.
- **Shared reader** [ResultReader.cs#L11-L32](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Common/ResultReader.cs#L11-L32): the other client services read the response with this async helper. It awaits `ReadFromJsonAsync` and turns an unexpected body into an error result instead of an exception.
- **Registration** [Client/Program.cs#L73-L76](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Program.cs#L73-L76): `AddHttpClient<IRoomService, RoomService>` gives the service a typed `HttpClient` that points to the API. The client also starts asynchronously: [Client/Program.cs#L156](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Program.cs#L156) (`await builder.Build().RunAsync()`).

### 2.3 The server stays asynchronous down to the database

- **Endpoint** [Server/Endpoints/Rooms/Detail.cs#L26-L30](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Server/Endpoints/Rooms/Detail.cs#L26-L30): `ExecuteAsync` returns the service's `Task` and passes on FastEndpoints' `CancellationToken`. If the browser stops the request, the token is cancelled.
- **Service** [Services/Rooms/RoomService.cs#L307-L344](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Services/Rooms/RoomService.cs#L307-L344): the query ends with EF Core's `SingleOrDefaultAsync(ctx)` ([L344](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Services/Rooms/RoomService.cs#L344)). While PostgreSQL works, the server thread is free to handle other requests.

```
Detail.razor.cs            await RoomService.GetDetailAsync(id)        (browser, UI thread free)
  └─ Client RoomService     await httpClient.SendAsync(...)             (fetch to /api/rooms/{id})
       └─ Endpoint Detail    return roomService.GetDetailAsync(id, ct)   (server)
            └─ Services RoomService  await ...SingleOrDefaultAsync(ct)   (PostgreSQL)
```

## 3. More async patterns used in the client

### 3.1 Several requests at the same time

[Rates.razor.cs#L117-L118](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rates/Rates.razor.cs#L117-L118): the rates page needs three independent pieces of data. `Task.WhenAll` starts the three requests together and waits for all of them, so the page loads in the time of the slowest request instead of the sum of all three.

### 3.2 No double submits while a request is running

- [ManageRooms.razor.cs#L104-L133](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/ManageRooms.razor.cs#L104-L133): `_isSaving` is set before `await RoomAdminService.CreateAsync(...)` and reset in `finally`, so it is also reset when the request fails.
- [ManageRooms.razor#L107](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/ManageRooms.razor#L107): the save button is disabled while `_isSaving` is true. The page stays responsive while it waits, but the admin cannot create the same room twice.

### 3.3 Polling with cancellation

After a Stripe payment, the webhook can reach the server a little after the guest is sent back to the confirmation page. The page asks the server again until the booking is marked as paid:

- [Confirmation.razor.cs#L83-L98](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Bookings/Confirmation.razor.cs#L83-L98): `await Task.Delay(PollInterval, ct)` waits between two requests without blocking the UI. `StateHasChanged()` shows the "waiting for payment" state on every attempt.
- [Confirmation.razor.cs#L30-L31](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Bookings/Confirmation.razor.cs#L30-L31) and [L103-L107](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Bookings/Confirmation.razor.cs#L103-L107): the page owns a `CancellationTokenSource` and cancels it in `Dispose`. When the guest leaves the page, the loop and the request in flight both stop.
- [Confirmation.razor.cs#L72-L79](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Bookings/Confirmation.razor.cs#L72-L79): the `OperationCanceledException` from that cancel is caught, because leaving the page is not an error.

### 3.4 Reloading after an event

[Detail.razor.cs#L102-L107](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/Detail.razor.cs#L102-L107): when the guest picks another language, the room is loaded again in that language. Event handlers are synchronous (`void`), so the handler does not use `async void`. Instead it starts the async work with `InvokeAsync(async () => ...)`, which runs it on Blazor's renderer, and then calls `StateHasChanged()` to show the new texts.

## Summary

| Rule | Where you can see it |
| --- | --- |
| Every backend call returns a `Task` | Shared interfaces return `Task<Result<T>>` ([IRoomService.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Shared/Rooms/IRoomService.cs#L8-L20)) |
| Pages load data without freezing | `OnInitializedAsync` / `OnParametersSetAsync` + a loading state ([Detail.razor.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/Detail.razor.cs#L94-L123)) |
| HTTP is sent and read asynchronously | `SendAsync` + `ReadFromJsonAsync` ([RoomService.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rooms/RoomService.cs#L84-L96)) |
| Async all the way to the database | Endpoint `ExecuteAsync` → EF `SingleOrDefaultAsync` ([Detail.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Server/Endpoints/Rooms/Detail.cs#L26-L30), [RoomService.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Services/Rooms/RoomService.cs#L344)) |
| Independent requests run in parallel | `Task.WhenAll` ([Rates.razor.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Rates/Rates.razor.cs#L117-L118)) |
| Requests can be cancelled | `CancellationToken` passed through every layer, cancelled on `Dispose` ([Confirmation.razor.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/f2d39d21a9f41e908965a7bdf460eb330b27ce4f/src/Rise.Client/Bookings/Confirmation.razor.cs#L103-L107)) |
