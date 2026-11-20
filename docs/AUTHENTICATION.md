# Authentication and authorization in the client

The website has two kinds of users. **Guests** search rooms and book without an account. The **administrator** manages bookings, rooms, rates and emails in the admin area under `/admin`. The Blazor WebAssembly client handles both: it knows who is logged in, protects every admin page, and sends the login cookie with every admin request to the API.

The server checks the same rules again for every API call. The client checks only decide what the user sees, so hiding a page in the client never replaces the check on the server.

All links point to commit [`7e7d0cc`](https://github.com/emiledeloof/rise-dev-group-4/tree/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40), so the line numbers stay correct when the code changes later.

## 1. Overview

```
Login.razor ──LoginAsync──▶ CookieAuthenticationStateProvider ──POST /api/identity/accounts/login──▶ server sets auth cookie
                                     │
                                     └─ GetAuthenticationStateAsync ──GET /api/identity/accounts/info──▶ email + roles
                                                │
                                                ▼  ClaimsPrincipal (Name, Email, Role = Administrator)
App.razor  CascadingAuthenticationState ─▶ AuthorizeRouteView ─▶ page with [Authorize(Roles = Administrator)]
                                                │ not allowed
                                                ▼
                                          RedirectToLogin ─▶ /login?returnUrl=...

every admin service ─ HttpClient + CookieHandler (sends the cookie) ─▶ endpoint with Roles(AppRoles.Administrator)
```

## 2. Setup in `Program.cs`

[Client/Program.cs#L47-L74](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Program.cs#L47-L74) registers everything the client needs for auth:

- [L62](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Program.cs#L62): `AddAuthorizationCore()` enables `[Authorize]`, `<AuthorizeView>` and `<AuthorizeRouteView>` in Blazor.
- [L65](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Program.cs#L65): our own `CookieAuthenticationStateProvider` replaces Blazor's default `AuthenticationStateProvider`. Blazor asks it who the current user is.
- [L67](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Program.cs#L67): the same instance is also registered as `IAccountManager`, so the login page and the state provider share one object. After a login, Blazor is told about the new user straight away.
- [L48](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Program.cs#L48) and [L73-L74](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Program.cs#L73-L74): the named `"SecureApi"` `HttpClient` used for login, logout and user info goes through the `CookieHandler`.

## 3. Authentication: who is logged in?

### 3.1 The cookie is sent with every request

[CookieHandler.cs#L17-L24](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieHandler.cs#L17-L24): in the browser, `HttpClient` becomes a `fetch` call. By default, `fetch` does not always send cookies.
- [L20](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieHandler.cs#L20) sets `credentials: include`, so the ASP.NET Identity cookie goes with every request.
- [L21](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieHandler.cs#L21) adds `X-Requested-With: XMLHttpRequest`. With this header, the server answers an unauthenticated call with `401` instead of a redirect to an HTML login page, which the client could not read as JSON.

The cookie itself is set by the server (`HttpOnly`), so JavaScript in the page cannot read or steal it. The client never stores a password or a token.

### 3.2 Logging in

- **Form** [Login.razor#L22-L62](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/Login.razor#L22-L62): only shown to users who are not logged in (`<NotAuthorized>`). [L33](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/Login.razor#L33) uses the shared FluentValidation validator [Shared/Identity/Accounts/Login.cs#L36-L43](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Shared/Identity/Accounts/Login.cs#L36-L43), so an empty or invalid email is rejected before any request is sent. [L24-L27](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/Login.razor#L24-L27) shows the errors of a failed login.
- **Code-behind** [Login.razor.cs#L14-L22](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/Login.razor.cs#L14-L22): calls `IAccountManager.LoginAsync`. On success, the admin goes back to the page they wanted to open (`returnUrl`) or to the dashboard `/admin`.
- **No open redirect** [Login.razor.cs#L24-L30](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/Login.razor.cs#L24-L30): `returnUrl` comes from the query string, so anyone can put any value in a link. `IsLocalUrl` only accepts relative paths inside the app. A link like `/login?returnUrl=https://evil.example` therefore cannot send the admin to another site after the login.
- **Request** [CookieAuthenticationStateProvider.cs#L39-L63](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L39-L63): posts email and password to `/api/identity/accounts/login`. If the login works, [L52](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L52) calls `NotifyAuthenticationStateChanged`, and every `<AuthorizeView>` and protected page renders again with the new user. If the server cannot be reached, the catch block logs the error and returns an error result instead of crashing the page.
- **Server side, for context** [Server/Endpoints/Identity/Accounts/Login.cs#L21-L49](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Server/Endpoints/Identity/Accounts/Login.cs#L21-L49): `PasswordSignInAsync` checks the password with lockout enabled ([L27](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Server/Endpoints/Identity/Accounts/Login.cs#L27)) and sets the cookie on success.

### 3.3 Turning the cookie into a user in Blazor

[CookieAuthenticationStateProvider.cs#L73-L114](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L73-L114): Blazor calls `GetAuthenticationStateAsync` when it needs to know the user. The client cannot read the `HttpOnly` cookie, so it asks the server.

- [L81](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L81): `GET /api/identity/accounts/info`. This endpoint ([Info.cs#L19-L38](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Server/Endpoints/Identity/Accounts/Info.cs#L19-L38)) requires a valid cookie and returns the email, the claims and the roles of the user.
- [L85-L97](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L85-L97): the answer becomes a list of claims. Each role becomes a `ClaimTypes.Role` claim, which is what `[Authorize(Roles = ...)]` checks. [L93](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L93) skips the name, email and role claims of the server, so they are not added twice.
- [L99-L101](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L99-L101): a `ClaimsIdentity` **with** an authentication type counts as authenticated.
- [L75-L77](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L75-L77) and [L104-L113](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L104-L113): the default is the anonymous user. A `401`, an unreachable server or an unexpected answer all end as "not logged in", never as "logged in by mistake".

### 3.4 Logging out

- **Link** [AdminLayout.razor#L80-L84](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Layout/AdminLayout.razor#L80-L84): every admin page has a "Log out" link in the sidebar.
- **Page** [Logout.razor.cs#L8-L14](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/Logout.razor.cs#L8-L14): logs out only when someone is logged in. [Logout.razor#L10-L26](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/Logout.razor#L10-L26) shows "Logging you out…" while the request runs and then offers to go back to the site or to log in again.
- **Request** [CookieAuthenticationStateProvider.cs#L116-L120](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L116-L120): the server deletes the cookie ([Logout.cs#L17-L21](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Server/Endpoints/Identity/Accounts/Logout.cs#L17-L21)), then `NotifyAuthenticationStateChanged` makes Blazor forget the user. The admin pages are no longer reachable without a new login.

## 4. Authorization: what may the user see?

### 4.1 Role names are shared with the server

[Shared/Identity/Roles.cs#L8-L11](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Shared/Identity/Roles.cs#L8-L11): `AppRoles.Administrator` lives in `Rise.Shared`. The client pages and the server endpoints use the same constant, so a typo in a role name is a compile error and not a silent security hole.

### 4.2 Every admin page requires the Administrator role

Each admin page declares the role it needs at the top of the file, for example:

- [BookingMatrix.razor#L3](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Pages/BookingMatrix.razor#L3) (`/admin`, the dashboard)
- [ManageRooms.razor#L3](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Rooms/ManageRooms.razor#L3) (`/admin/rooms`)
- [Rates.razor#L3](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Rates/Rates.razor#L3) (`/admin/rates`)
- [AdminDetail.razor#L3](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Bookings/AdminDetail.razor#L3) (`/admin/bookings/{id}`)

```razor
@attribute [Authorize(Roles = AppRoles.Administrator)]
```

All 15 pages under `/admin/...` have this attribute: booking matrix, booking list, booking detail, bill, invoices, guests, room types, rooms, amenities, closures, rates, extra services, promotion codes, and both email template pages. The guest pages (home, search, room detail, booking flow, payment) have no attribute, because guests book without an account.

### 4.3 The router enforces the attribute

[App.razor#L1-L12](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/App.razor#L1-L12):

- `CascadingAuthenticationState` ([L1](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/App.razor#L1)) passes the current user to every component.
- `AuthorizeRouteView` ([L4](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/App.razor#L4)) reads the `[Authorize]` attribute of the page before rendering it. If the user is not allowed, it renders `<NotAuthorized>` ([L5-L7](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/App.razor#L5-L7)) instead. The protected page never runs, so it does not even load its data.

### 4.4 Not logged in vs. wrong role

[RedirectToLogin.razor.cs#L13-L24](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/RedirectToLogin.razor.cs#L13-L24) handles the two cases differently:

- **Not logged in** ([L19-L23](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/RedirectToLogin.razor.cs#L19-L23)): redirect to `/login?returnUrl=<current page>`. `replace: true` replaces the history entry, so the back button does not lead to the blocked page again. After the login, the admin lands on the page they wanted (see 3.2).
- **Logged in without the role**: no redirect, otherwise the user would loop between the page and the login. [RedirectToLogin.razor#L1-L4](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/RedirectToLogin.razor#L1-L4) shows "You don't have permission to view this page."

The entry point for the admin is a discreet link in the footer ([Footer.razor#L15-L16](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Layout/Footer.razor#L15-L16)). It goes to `/admin`, not `/login`: a logged-in admin lands on the dashboard straight away, and everyone else is sent to the login page by the mechanism above.

### 4.5 Showing content depending on the user

`<AuthorizeView>` renders a different part of a page depending on the user, without a separate route:

- [Login.razor#L5-L22](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/Login.razor#L5-L22): a logged-in user sees who they are logged in as instead of the form.
- [Logout.razor#L10-L26](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/Logout.razor#L10-L26): "Logging you out…" while logged in, the "Logged out" message afterwards.

## 5. Authorized API calls

Hiding a page is not enough: the data comes from the API, and the API must check the user too.

- **Client** [Client/Program.cs#L82-L158](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Program.cs#L82-L158): every service that calls admin endpoints (bookings, billing, guests, invoices, rates, extras, room types, promotion codes, amenities, rooms, closures, email templates) gets its typed `HttpClient` with `.AddHttpMessageHandler<CookieHandler>()`, so the cookie goes with each admin request. The public room search ([L76-L80](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Program.cs#L76-L80)) does not need it.
- **Server** for example [Server/Endpoints/Bookings/Index.cs#L12-L16](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Server/Endpoints/Bookings/Index.cs#L12-L16): `Roles(AppRoles.Administrator)` with the same shared constant. Every endpoint either requires the Administrator role or is explicitly marked `AllowAnonymous()` (e.g. [Rooms/Detail.cs#L20](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Server/Endpoints/Rooms/Detail.cs#L20) for the public room page). FastEndpoints requires a logged-in user by default, so a forgotten line fails closed.
- [Server/Program.cs#L133-L134](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Server/Program.cs#L133-L134): `UseAuthentication()` reads the cookie, `UseAuthorization()` checks the roles.

So someone who changes the client code in the browser can open the page layout of `/admin/rooms`, but every request for data or every change is rejected with `401`/`403`.

## 6. Tests

The bUnit tests render pages with a fake user via `this.AddAuthorization()`:

- [LogoutShould.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/tests/Rise.Client.Tests/Identity/LogoutShould.cs): logs out a logged-in admin ([L14-L23](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/tests/Rise.Client.Tests/Identity/LogoutShould.cs#L14-L23)), does nothing when already logged out ([L25-L34](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/tests/Rise.Client.Tests/Identity/LogoutShould.cs#L25-L34)) and shows the waiting message ([L47-L56](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/tests/Rise.Client.Tests/Identity/LogoutShould.cs#L47-L56)).
- [AdminLayoutShould.cs#L11-L19](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/tests/Rise.Client.Tests/Layout/AdminLayoutShould.cs#L11-L19): the admin sidebar links to the logout page.
- The admin page tests log in a fake administrator first, e.g. [AmenitiesPageShould.cs#L23](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/tests/Rise.Client.Tests/Amenities/AmenitiesPageShould.cs#L23): `SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator)`.

## Summary

| Requirement | Where you can see it |
| --- | --- |
| The client knows who is logged in | `CookieAuthenticationStateProvider` asks `/api/identity/accounts/info` and builds the claims ([L73-L114](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L73-L114)) |
| Login and logout | [Login.razor.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/Login.razor.cs#L14-L22), [Logout.razor.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/Logout.razor.cs#L8-L14), state change via `NotifyAuthenticationStateChanged` |
| The cookie goes with every admin request | `CookieHandler` ([L17-L24](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/CookieHandler.cs#L17-L24)) on every admin `HttpClient` |
| Admin pages need the Administrator role | `@attribute [Authorize(Roles = AppRoles.Administrator)]` on all 15 `/admin` pages, enforced by `AuthorizeRouteView` ([App.razor](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/App.razor#L4-L8)) |
| Unauthenticated users are sent to the login and back | `RedirectToLogin` + `returnUrl` ([L13-L24](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/RedirectToLogin.razor.cs#L13-L24)), checked against open redirects ([Login.razor.cs#L24-L30](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/Login.razor.cs#L24-L30)) |
| UI depends on the user | `<AuthorizeView>` in [Login.razor](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/Login.razor#L5-L22) and [Logout.razor](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Client/Identity/Logout.razor#L10-L26) |
| The server checks again | `Roles(AppRoles.Administrator)` on the endpoints ([Bookings/Index.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/7e7d0cc0bf3d3087e09ff896f8153d4d92c5fc40/src/Rise.Server/Endpoints/Bookings/Index.cs#L12-L16)) |
