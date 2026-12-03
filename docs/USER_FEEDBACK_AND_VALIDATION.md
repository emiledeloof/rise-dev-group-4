# User feedback and validation

This page explains how RISE checks the input of a user and how every page tells the user what happened. Both topics belong together: a rule that is broken on the server ends up as a message on the screen, and the user should see that message in the same place and the same style on every page.

The short version:

- **Validation** is done in layers. The same FluentValidation rules run in the browser and on the server, the services check rules that need the database, and the domain entities guard their invariants as a last safety net.
- **Feedback** uses only two components: a **toast** for the outcome of an action, and an **inline alert** for a message that has to stay on screen. No page writes its own Bulma `.notification` boxes or its own message helpers.

All code links point to commit [`c5aaa6d`](https://github.com/emiledeloof/rise-dev-group-4/tree/c5aaa6df29ede18d9a8426d33a863653dcf59484), so the line numbers stay correct when the code changes later. Most examples come from the admin amenities page, because it uses every part of the strategy on one page.

## Overview

```
Browser                                                         Server
───────                                                         ──────
EditForm + <FluentValidationValidator />                        FastEndpoints runs the same validator
  │ shared rules from Rise.Shared                                 │ invalid → 400, the endpoint is not called
  │ invalid → <ValidationMessage> under the field                 ▼
  ▼ valid → OnValidSubmit                                       Service: rules that need the database
Client service ──HTTP──────────────────────────────────────────▶  │ duplicate name → Result.Conflict
                                                                  │ unknown id     → Result.NotFound
                                                                  ▼
                                                                Domain entity: Guard.Against (last safety net)
                                                                  │
                                                                GlobalResponseSender: ResultStatus → HTTP status
ResultReader ◀──────────────────── Result<T> as JSON ─────────────┘
  │ unexpected body → Result.Error("The server could not handle the request …")
  ▼
Page: result.FirstError(fallback)
  ├─ action done (save, delete, toggle)      → toast   (ToastService)
  └─ form stays open / list failed to load   → inline alert (<InlineAlert>)
```

## 1. Validation

### 1.1 One set of rules for client and server

The rules for a request live next to the request in `Rise.Shared`, as a nested `Validator : AbstractValidator<>`. `Rise.Shared` is referenced by the client and by the server, so both sides run **exactly the same rules** and the messages are written only once.

[AmenityRequest.cs#L30-L53](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Shared/Amenities/AmenityRequest.cs#L30-L53): the create and edit forms of an amenity share their fields, so their rules are written once in an abstract `FormValidator<TForm>`. An English name is required, only supported languages are allowed, a name has at most 100 characters, and the icon must look like a Font Awesome name. Every rule has a `WithMessage` written for the admin, not for a developer.

- [L63-L65](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Shared/Amenities/AmenityRequest.cs#L63-L65): `Create.Validator` only inherits the form rules.
- [L81-L90](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Shared/Amenities/AmenityRequest.cs#L81-L90): `Edit.Validator` adds the rule for the id.
- The base validator is `abstract` on purpose ([L29](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Shared/Amenities/AmenityRequest.cs#L29)): FastEndpoints then only registers the validators of the real requests.

### 1.2 In the browser: feedback before the request is sent

The client uses [Blazored.FluentValidation](https://github.com/Blazored/FluentValidation) (imported for every page in `_Imports.razor`). It plugs the shared validator into Blazor's `EditForm`:

- [Amenities.razor#L96-L97](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Amenities/Amenities.razor#L96-L97): `<EditForm Model="_formModel" OnValidSubmit="SaveAsync">` with `<FluentValidationValidator />` inside. The validator is found by the type of the model, so the page does not name it.
- [Amenities.razor#L116](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Amenities/Amenities.razor#L116): `<ValidationMessage For="() => _formModel.Names" class="help is-danger" />` shows the message of a broken rule directly under its field.
- `SaveAsync` is only called through `OnValidSubmit`, so an invalid form never reaches the API ([Amenities.razor.cs#L100-L103](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Amenities/Amenities.razor.cs#L100-L103)).

The client check is only for comfort: the user gets the message at once and no request is wasted. It is **never** trusted, because anyone can call the API without our client.

### 1.3 On the server: the same rules again

[Server/Program.cs#L79-L83](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Server/Program.cs#L79-L83): FastEndpoints scans the `Rise.Shared` assembly for validators (`o.Assemblies`) and includes validators that inherit from abstract classes (`IncludeAbstractValidators`). Before an endpoint's `ExecuteAsync` runs, FastEndpoints validates the request with the matching validator. If a rule is broken, the endpoint is not called and the server answers with **400 Bad Request**.

So an endpoint and its service can assume that the request has the right shape: required fields are there, lengths and formats are right.

### 1.4 In the services: rules that need the database

A validator only sees the request. Rules that need data, for example "this name is already used" or "this booking is already settled", are checked in the service, which returns the matching `Ardalis.Result` instead of throwing:

| Situation | Result | HTTP | Example |
| --- | --- | --- | --- |
| A field is valid in shape but not in the current data | `Result.Invalid(new ValidationError(...))` | 400 | Extra service doesn't exist or is not active anymore ([BillingService.cs#L115-L119](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Services/Billing/BillingService.cs#L115-L119)) |
| The action clashes with the current state | `Result.Conflict("...")` | 409 | Name already used ([AmenityService.cs#L54-L58](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Services/Amenities/AmenityService.cs#L54-L58)), amenity still offered by a room type ([L127](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Services/Amenities/AmenityService.cs#L127)) |
| The id doesn't exist | `Result.NotFound("...")` | 404 | Amenity with id … was not found |
| Something else went wrong | `Result.Error("...")` | 422 | |

The text in these results is written for the end user, because the client shows it as it is (section 2.3).

### 1.5 In the domain: the last safety net

Entities protect their invariants in constructors and property setters with `Guard.Against`, for example [Amenity.cs#L24](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Domain/Rooms/Amenity.cs#L24) (`Guard.Against.NullOrWhiteSpace(value)` for the icon). A broken guard throws an exception, so it is a **bug**, not a user mistake: the validator in front should have caught it. `UseDefaultExceptionHandler()` ([Server/Program.cs#L200](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Server/Program.cs#L200)) turns it into a 500 and logs it, and the client shows a general error message (section 2.2).

### 1.6 Summary of the layers

| Layer | Where | Checks | What the user sees |
| --- | --- | --- | --- |
| Client | `EditForm` + `<FluentValidationValidator />` | Shared rules (shape, length, format) | Red text under the field, no request sent |
| Endpoint | FastEndpoints + same validator | Shared rules again, for calls not made by our client | 400; the client shows a general error |
| Service | `Rise.Services` | Rules that need the database | Text of the `Result` in a toast or inline alert |
| Domain | `Guard.Against` in entities | Invariants of the entity | 500 + log; general error message |

## 2. From the server's answer to a message

### 2.1 The server always sends a `Result`

Endpoints don't send their response themselves (`ep.DontAutoSendResponse()`, [Server/Program.cs#L206-L212](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Server/Program.cs#L206-L212)). The global post processor [GlobalResponseSender.cs#L17-L54](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Server/Processors/GlobalResponseSender.cs#L17-L54) sends the `Result` as JSON and picks the HTTP status from `ResultStatus` (Invalid → 400, NotFound → 404, Conflict → 409, Error → 422, …). The body always has the same shape, so the client can read every answer the same way.

### 2.2 The client never trusts a body blindly

[ResultReader.cs#L18-L33](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Common/ResultReader.cs#L18-L33): a 401, an empty 500 or the 400 of a FastEndpoints validation error do not have a `Result` body. Read as a `Result`, such a body could look like a success. The reader therefore checks that the status in the body matches the HTTP status. If it doesn't, it logs a warning and returns `Result.Error("The server could not handle the request, please try again.")`. A page never shows a raw exception or JSON to the user.

### 2.3 One way to pick the text: `FirstError`

[ResultExtensions.cs#L11-L14](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Common/ResultExtensions.cs#L11-L14): `result.FirstError("fallback")` returns, in this order:

1. the first error text of the server (e.g. "'Wifi' is still offered by a room type and cannot be deleted."),
2. else the first validation message (from `Result.Invalid`),
3. else the fallback text of the page (e.g. "The amenity could not be saved.").

Pages always use `FirstError` and never `result.Errors.FirstOrDefault()`, which would show nothing for a `Result.Invalid`.

## 3. User feedback in the client

Every page gives feedback in the same way. Which component to use depends on **how long the message has to stay**:

| Situation | Component | Example |
| --- | --- | --- |
| Outcome of an action: save, delete, switch on/off, send | **Toast** (`ToastService`) | "Amenity 'Wifi' saved." |
| A page or list could not be loaded | **Inline alert** | "The amenities could not be loaded." |
| Error inside a form or dialog that stays open | **Inline alert** in the form | "An amenity with this name already exists." |
| A delete that was refused in a confirm box | **Inline alert** in the box | |
| A lasting success, e.g. on a page without further action | **Inline alert** with `Kind="FeedbackKind.Success"` | "Your password has been changed." |
| A broken field rule | `<ValidationMessage class="help is-danger" />` | "A name in English is required." |
| A neutral hint | Bulma `notification is-info` / `is-warning` | A missing translation |

### 3.1 Toasts for the outcome of an action

[ToastService.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Common/ToastService.cs) is a singleton the pages inject as `Toasts`. It offers `Success(text)`, `Error(text)` and a shortcut for results:

```csharp
// returns true on success, so the page can reload its list
if (Toasts.FromResult(result, $"Amenity '{name}' deleted.", "The amenity could not be deleted."))
    await LoadAsync();
```

[ToastService.cs#L68-L82](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Common/ToastService.cs#L68-L82): `FromResult` shows the success text for Ok / Created / NoContent, and otherwise `result.FirstError(fallback)` as an error.

The behaviour is the same on every page:

| Rule | Why | Code |
| --- | --- | --- |
| At most 3 toasts, the oldest makes room | More would cover the page on a phone | [L18-L20](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Common/ToastService.cs#L18-L20) |
| A success closes after 4 s, an error after 8 s | An error needs more time to read | [L47-L55](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Common/ToastService.cs#L47-L55) |
| A blank text shows nothing | It would push a real toast out | [L99-L103](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Common/ToastService.cs#L99-L103) |
| Every toast has a close button | The user decides, not only the timer | [ToastHost.razor#L5](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Components/ToastHost.razor#L5) |

The toasts are rendered by one `<ToastHost />`, placed once in [MainLayout.razor#L11](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Layout/MainLayout.razor#L11) and once in [AdminLayout.razor#L119](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Layout/AdminLayout.razor#L119). Pages never add another host.

**Mobile first** ([ToastHost.razor.css#L1-L30](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Components/ToastHost.razor.css#L1-L30)): on a phone the stack spans the full width at the bottom, above the home bar (`env(safe-area-inset-bottom)`) and above the mobile bottom nav, where the thumb is. From 769px on it is a narrow stack in the top right corner. The empty stack has `pointer-events: none`, so it never blocks a click on the page.

### 3.2 Inline alerts for messages that stay

[InlineAlert.razor](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Components/InlineAlert.razor) is the shared message card. It renders **nothing** while `Message` is null or blank, so a page binds it to a nullable field and needs no `@if`:

```razor
@* list failed to load: a toast would be gone before the admin sees the empty table *@
<InlineAlert Message="@(_loadFailed ? "The amenities could not be loaded." : null)" />

@* error of a form that stays open, so the admin can fix the name *@
<InlineAlert Message="@_formError" />

@* lasting success *@
<InlineAlert Message="Your password has been changed." Kind="FeedbackKind.Success" />

@* child content goes under the message *@
<InlineAlert Message="@Text["PleaseCorrectFields"]"><ValidationSummary /></InlineAlert>
```

- [InlineAlert.razor.cs#L42-L43](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Components/InlineAlert.razor.cs#L42-L43): an error gets `role="alert"` and is read out at once by screen readers, a success gets `role="status"` and is read when the reader is idle. Don't wrap it in another `role="alert"`, or it is read twice.
- The colors come from `FeedbackKind` ([FeedbackKind.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Common/FeedbackKind.cs)): olive green for success and burgundy for errors, with an icon. They match the calm, luxurious look of the site better than the bright Bulma defaults, and the icon means the meaning does not depend on color alone.
- The toasts use the same component ([ToastHost.razor#L5](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Components/ToastHost.razor#L5)), so a toast and an inline alert look the same.

### 3.3 Example: saving an amenity

[Amenities.razor.cs#L103-L133](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Amenities/Amenities.razor.cs#L103-L133) combines both:

1. The form is valid in the browser, so `SaveAsync` sends it.
2. The server answers `Conflict` because the name is already used. The form **stays open** and the message is set in `_formError`, shown by the inline alert next to the save button ([Amenities.razor#L129](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Amenities/Amenities.razor#L129)). A toast would disappear while the admin is still fixing the name.
3. On success, the form closes and a toast confirms "Amenity 'Wifi' saved.". The dialog is gone, so a lasting message has nowhere to stay.

### 3.4 Shared components that handle their own feedback

Some components already do part of the work, so pages don't track that state themselves:

| Component | What it does | Code |
| --- | --- | --- |
| `ToggleSwitch` | Disabled while the handler runs (no double clicks). If the handler doesn't accept the change, the slider goes back by itself. The page only shows the toast. | [ToggleSwitch.razor.cs#L56-L74](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Components/ToggleSwitch.razor.cs#L56-L74), used in [Amenities.razor.cs#L135-L149](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Amenities/Amenities.razor.cs#L135-L149) |
| `RowActions` | Edit and delete buttons of a table row. Asks for the delete confirmation itself and blocks a second confirm while the delete runs. | [RowActions.razor.cs#L74-L88](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Components/RowActions.razor.cs#L74-L88) |
| `UnsavedChangesGuard` | Asks before a dirty form is closed or replaced, so input is not lost silently. | [UnsavedChangesGuard.razor.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Components/UnsavedChangesGuard.razor.cs) |
| `Button` | `IsLoading` shows a spinner and disables the button while a request runs. | [Amenities.razor#L132](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/src/Rise.Client/Amenities/Amenities.razor#L132) |

### 3.5 What we don't do

- No hand-written Bulma `.notification is-danger` / `is-success` boxes for errors or results.
- No own message fields per action (`_successMessage`, `_deleteError`, …) or own helpers to show them.
- No `result.Errors.FirstOrDefault()`; use `result.FirstError(fallback)`.
- No second `<ToastHost />` on a page.
- No pending ids or version counters to make a switch go back; `ToggleSwitch` does that.

## 4. Testing feedback

Client tests (bUnit) register a real `ToastService` and assert on its items. Inline alerts are found by their CSS classes:

```csharp
private readonly ToastService _toasts = new();

public AmenitiesPageShould()
{
    Services.AddSingleton(_toasts);
    // ...
}

// toast after an action
_toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("Hairdryer");

// inline alert after a failed load
cut.Find(".inline-alert.is-error").TextContent.ShouldContain("could not be loaded");
```

See [AmenitiesPageShould.cs#L56](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/tests/Rise.Client.Tests/Amenities/AmenitiesPageShould.cs#L56) and [L75](https://github.com/emiledeloof/rise-dev-group-4/blob/c5aaa6df29ede18d9a8426d33a863653dcf59484/tests/Rise.Client.Tests/Amenities/AmenitiesPageShould.cs#L75). Layout tests need a `ToastService` too, because the layouts contain the `<ToastHost />`. Validators in `Rise.Shared` are plain classes and can be tested without Blazor or a server.

## Checklist for a new page or endpoint

- Is there a `Validator` next to the request in `Rise.Shared`, with a readable `WithMessage` for each rule?
- Does the form use `<FluentValidationValidator />`, `OnValidSubmit` and a `<ValidationMessage class="help is-danger" />` per field?
- Does the service return `Result.Invalid` / `Conflict` / `NotFound` with a text for the user instead of throwing?
- Does the entity guard its invariants with `Guard.Against`?
- After an action: a toast via `Toasts.FromResult(...)`?
- Failed load, or an error in a form that stays open: an `<InlineAlert>`?
- Is the server text taken with `result.FirstError(fallback)`?
- Do the tests assert the toast or the `.inline-alert`?
