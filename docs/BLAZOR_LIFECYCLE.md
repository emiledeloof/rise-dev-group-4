# The Blazor render engine and lifecycle methods

This page explains how Blazor turns a component into HTML, when it renders again, and which lifecycle methods run in which order. It uses a component I wrote for the guest side of the website:

**Room detail page** `Rooms/Detail` ([Detail.razor](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor), [Detail.razor.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs)): opened from a search result at `/rooms/{id}`. It loads the room from the API and shows its photos, characteristics, amenities and policies, in the language the guest picked.

Commits where I built it: [view room photographs](https://github.com/emiledeloof/rise-dev-group-4/commit/80c7147ae7982926b0c12d97c98880ffd7a11dbc), [view room characteristics](https://github.com/emiledeloof/rise-dev-group-4/commit/3145d06d43822867adf3ec4963c5a03287f90d99).

All code links point to commit [`09edbc6`](https://github.com/emiledeloof/rise-dev-group-4/tree/09edbc6c50d6e4939a0319cbdedab1b32eeefc41), so the line numbers stay correct when the code changes later.

## 1. How the render engine works

### 1.1 Razor becomes C# code

A `.razor` file is not HTML that the browser loads. At build time the Razor compiler turns it into a C# class with a `BuildRenderTree` method. Every tag, attribute and `@if` / `@foreach` becomes a call that adds a *frame* to a render tree. For example, the room name in [Detail.razor#L41](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor#L41) becomes roughly:

```csharp
// generated from <h1 class="room-hero-title">@_room.Name</h1>
builder.OpenElement(12, "h1");
builder.AddAttribute(13, "class", "room-hero-title");
builder.AddContent(14, _room.Name);
builder.CloseElement();
```

The numbers are fixed *sequence numbers* for each place in the source code. The renderer uses them to match the old tree with the new one.

The detail page has two files: the markup in [Detail.razor](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor) and the code-behind in [Detail.razor.cs#L14](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L14) (`public partial class Detail`). The compiler merges them into one class. It inherits `LocalizedComponentBase` ([LocalizedComponentBase.cs#L33-L46](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Common/LocalizedComponentBase.cs#L33-L46)), which inherits Blazor's `ComponentBase`, where the lifecycle methods are defined.

### 1.2 Render tree, diff, DOM update

```
state changes (field, parameter)
        │
        ▼
StateHasChanged()  ── queues the component for rendering
        │
        ▼
BuildRenderTree()  ── new render tree in memory (C# objects, no DOM yet)
        │
        ▼
diff old tree ↔ new tree  ── by sequence number (and @key)
        │
        ▼
list of edits  ── "change text of node 14", "insert <section>", "remove <p>"
        │
        ▼
JS part of Blazor applies only these edits to the real DOM
```

Blazor never rebuilds the whole page. When the room is reloaded in another language, only the texts that really changed (amenity names, bed type, …) are written to the DOM.

### 1.3 When does Blazor render?

A component renders:

1. **after its parameters are set** (the first time, and every time they change),
2. **after an async lifecycle method**: once at its first unfinished `await`, and once again when it is done,
3. **after an event handler from the markup** (`@onclick`, `@onchange`, …) has finished,
4. **when `StateHasChanged()` is called** in the code, for example after an event that does not come from the markup.

The detail page uses rules 1, 2 and 4 (sections 2.4 and 2.6).

### 1.4 Conditional markup = parts of the tree that come and go

[Detail.razor#L9-L170](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor#L9-L170): the page has three states. Depending on the fields, `BuildRenderTree` outputs a different tree:

| State | Condition | Markup |
| --- | --- | --- |
| Loading | `_isLoading` | "Loading room details" ([L9-L15](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor#L9-L15)) |
| Error | `_room is null` | error message + back button ([L16-L23](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor#L16-L23)) |
| Loaded | otherwise | hero, details, gallery, stay card ([L24-L170](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor#L24-L170)) |

The state fields are declared in [Detail.razor.cs#L45-L52](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L45-L52). The lifecycle methods (section 2) only change these fields; the render engine decides which DOM to show.

Inside the loaded state, the markup reads computed properties of the code-behind, for example `HasCharacteristics` ([Detail.razor.cs#L85-L86](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L85-L86)) used in [Detail.razor#L73-L93](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor#L73-L93). These properties are evaluated again on every render, so they always match the current state without extra code.

## 2. The lifecycle methods

### 2.1 Order

```
component created, [Inject] properties filled
        │
SetParametersAsync      ← [Parameter], [SupplyParameterFromQuery] are set
        │
OnInitialized(Async)    ← ONCE per component instance
        │
OnParametersSet(Async)  ← first time AND every time the parameters change
        │
render  ──▶  OnAfterRender(Async)(firstRender)   ← after the DOM is updated
        │
  … events / StateHasChanged / new parameters → render again …
        │
Dispose                 ← component removed from the page
```

For the async versions: if the returned `Task` is not finished yet, Blazor **renders once before awaiting it** and once again after it. That is why the page has a loading state.

### 2.2 Parameters

- [Detail.razor#L2](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor#L2): `@page "/rooms/{RoomId:int}"`. The router fills `RoomId` ([Detail.razor.cs#L20](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L20)) from the URL.
- [Detail.razor.cs#L25-L40](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L25-L40): `[SupplyParameterFromQuery]` fills the search dates from `?checkIn=…&checkOut=…`, so the back button can go to the same search results ([BackUrl, L56-L58](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L56-L58)).
- [Detail.razor.cs#L43](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L43): `[Inject]` properties are set **before** any lifecycle method runs, so `RoomService` can be used in all of them.

### 2.3 `OnInitializedAsync`: one-time setup

[Detail.razor.cs#L125-L129](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L125-L129):

- `await LoadTextAsync()` loads the translated texts of the page (helper of the base class, [LocalizedComponentBase.cs#L39-L45](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Common/LocalizedComponentBase.cs#L39-L45)).
- `TextProvider.LanguageChanged += HandleLanguageChanged` subscribes to the language switch.

Both belong in `OnInitializedAsync` because they must happen **once** per instance. Subscribing in `OnParametersSetAsync` would add one more handler every time the parameters change, and the room would be loaded several times per language switch.

### 2.4 `OnParametersSetAsync`: load data that depends on parameters

[Detail.razor.cs#L94-L99](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L94-L99): the room is loaded here and **not** in `OnInitializedAsync`. The reason: when the guest navigates from `/rooms/3` to `/rooms/4`, the router keeps the same `Detail` instance and only sets a new `RoomId`. `OnInitializedAsync` does not run again, but `OnParametersSetAsync` does. If the room were loaded in `OnInitializedAsync`, the page would keep showing room 3.

The method first sets `_isLoading = true` and `_room = null`, so the old room is never shown with the new id. While `await LoadRoomAsync()` ([L109-L123](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L109-L123)) is waiting for the API, Blazor renders the loading state (rule 2). When the API answers, `LoadRoomAsync` sets `_room` or `_errorMessage` and `_isLoading = false`, and Blazor renders again automatically: no `StateHasChanged()` needed here.

### 2.5 `OnAfterRender(Async)`: not needed here

`OnAfterRenderAsync(bool firstRender)` runs after the DOM was updated. It is the place for work that needs the real DOM, for example JavaScript interop or setting the focus on an element. The detail page only shows data and has no JavaScript, so it does not override it. Changing state in `OnAfterRender` would also need an extra `StateHasChanged()` and can easily cause an endless render loop, so data is always loaded in `OnInitializedAsync` / `OnParametersSetAsync` instead.

### 2.6 Events from outside: `InvokeAsync` + `StateHasChanged`

[Detail.razor.cs#L101-L107](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L101-L107): the amenities and bed types come from the API in the guest's language, so a language switch must load the room again.

The language switch is a C# event of the text provider ([LocalizedComponentBase.cs#L24](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Common/LocalizedComponentBase.cs#L24)), not an event from the markup of this page and not a lifecycle method. So rule 4 of section 1.3 applies: Blazor does not know that the state changed.

- `InvokeAsync(...)` runs the code on the renderer's dispatcher, where component code is allowed to run and render.
- `StateHasChanged()` after the reload tells Blazor to render the new texts.
- The handler is `void` (the signature of an `EventHandler`) but does not use `async void`: it hands the async work to `InvokeAsync` and discards the task with `_ =`.

### 2.7 `Dispose`: clean up

[Detail.razor.cs#L131-L134](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L131-L134): the page implements `IDisposable` ([L14](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L14)). Blazor calls `Dispose` when the guest leaves the page. The text provider lives much longer than the page, so without `-=` it would keep a reference to the old page: the page could never be garbage-collected and would still reload the room on each language switch, although nobody sees it.

## 3. One visit, step by step

The guest clicks a room card in the search results → `/rooms/3?checkIn=2026-10-14&checkOut=2026-10-17`.

| # | What happens | Code | Rendered |
| --- | --- | --- | --- |
| 1 | Router creates `Detail`, injects `RoomService`, sets `RoomId = 3` and the query dates | [L20-L43](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L20-L43) | – |
| 2 | `OnInitializedAsync`: load texts, subscribe to language changes | [L125-L129](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L125-L129) | loading state, if the texts are not ready yet |
| 3 | `OnParametersSetAsync`: `_isLoading = true`, API call starts | [L94-L99](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L94-L99) | loading state |
| 4 | API answers, `_room` set, `_isLoading = false` | [L109-L123](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L109-L123) | full page (or error state) |
| 5 | Guest switches the language | [L101-L107](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L101-L107) | page renders again after `StateHasChanged()`, only changed texts in the DOM |
| 6 | Guest opens another room `/rooms/4` | same instance → only `OnParametersSetAsync` again | loading state, then room 4 |
| 7 | Guest leaves the page | [L134](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L134) `Dispose` | – |

## Summary

| Concept | Where you can see it |
| --- | --- |
| Razor markup + code-behind = one component class | [Detail.razor](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor) + [Detail.razor.cs#L14](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L14) |
| State fields decide which tree is rendered | loading / error / loaded ([Detail.razor#L9-L24](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor#L9-L24)) |
| `OnInitializedAsync` = once | texts + event subscription ([Detail.razor.cs#L125-L129](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L125-L129)) |
| `OnParametersSetAsync` = on every parameter change | load the room for the `RoomId` in the URL ([Detail.razor.cs#L94-L99](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L94-L99)) |
| Render before and after an `await` | loading state ([Detail.razor#L9-L15](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor#L9-L15)) |
| `InvokeAsync` + `StateHasChanged` for outside events | language switch ([Detail.razor.cs#L101-L107](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L101-L107)) |
| `Dispose` = clean up | unsubscribe ([Detail.razor.cs#L134](https://github.com/emiledeloof/rise-dev-group-4/blob/09edbc6c50d6e4939a0319cbdedab1b32eeefc41/src/Rise.Client/Rooms/Detail.razor.cs#L134)) |
