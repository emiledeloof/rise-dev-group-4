# Authentication and authorization

This page explains how users log in to RISE, how the session cookie works and why it is safe, and how the Blazor client protects the admin area.

The website has two kinds of users. **Guests** search rooms and book without an account. The **administrator** manages bookings, rooms, rates and emails in the admin area under `/admin`. The Blazor WebAssembly client knows who is logged in, protects every admin page, and sends the login cookie with every admin request to the API.

The server checks the same rules again for every API call. The client checks only decide what the user sees, so hiding a page in the client never replaces the check on the server.

All code links point to commit [`aa195d6`](https://github.com/emiledeloof/rise-dev-group-4/tree/aa195d69823d77dac179cb91251ff798e64d134a), so the line numbers stay correct when the code changes later.

## Overview

RISE uses the standard ASP.NET Core Identity library for authentication. We do not use custom crypto, custom password hashing or a custom token format. Identity handles password hashing, account lockout, sign-in and the session cookie. We only configure it.

| Part | Technology |
| --- | --- |
| User store | ASP.NET Core Identity on PostgreSQL (EF Core, `ApplicationDbContext`) |
| Session | Encrypted authentication cookie (Identity application scheme) |
| Client | Blazor WebAssembly, served from the same origin as the API |
| Roles | One role: `Administrator` (`Rise.Shared/Identity/Roles.cs`) |
| Registration | None. There is no self-registration; admins are created by the team |

Guests do not log in. The public booking flow (search, booking, payment) is anonymous. Only administrators log in, to reach the admin area.

```
Login.razor ──LoginAsync──▶ CookieAuthenticationStateProvider ──POST /api/identity/accounts/login──▶ server sets auth cookie
                                     │
                                     └─ GetAuthenticationStateAsync ──GET /api/identity/accounts/info──▶ email + roles
                                                │
                                                ▼  ClaimsPrincipal (Name, Email, Role = Administrator)
App.razor  CascadingAuthenticationState ─▶ AuthorizeRouteView ─▶ page with [Authorize(Policy = AdministratorsOnly)]
                                                │ not allowed
                                                ▼
                                          RedirectToLogin ─▶ /login?returnUrl=...

every admin service ─ HttpClient + CookieHandler (sends the cookie) ─▶ endpoint with Policies(AppPolicies.AdministratorsOnly)
```

## Login flow

1. The admin enters email and password in the Blazor client.
2. The client sends `POST /api/identity/accounts/login` with the credentials as JSON.
3. The server checks the password with Identity's `SignInManager.PasswordSignInAsync`. Failed attempts count towards the account lockout.
4. On success, the server sets the authentication cookie in the response. The client never sees or stores a token itself.
5. The client calls `GET /api/identity/accounts/info` to find out who is logged in and which roles they have. This is only used to show or hide UI.
6. All later API calls send the cookie automatically (`CookieHandler` in the client).
7. `POST /api/identity/accounts/logout` removes the cookie.

The relevant code:

| File | Purpose |
| --- | --- |
| `src/Rise.Server/Program.cs` | Registers Identity and configures the cookie (`ConfigureApplicationCookie`) |
| `src/Rise.Server/Endpoints/Identity/Accounts/Login.cs` | Login endpoint |
| `src/Rise.Server/Endpoints/Identity/Accounts/Logout.cs` | Logout endpoint |
| `src/Rise.Server/Endpoints/Identity/Accounts/Info.cs` | Returns the current user, roles and claims |
| `src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs` | Client-side login state |
| `src/Rise.Client/Identity/CookieHandler.cs` | Makes the browser send the cookie on API calls |

### Login logging

`Login.cs` writes a security log entry for every login attempt (and `Logout.cs` for every logout), with the entered email and the client IP (the real IP behind the proxy, thanks to `UseForwardedHeaders`). Passwords and 2FA codes are never logged. The entries go through Serilog to the console, the `Logs/` file and, when `Loki:Url` is set, to Grafana Loki.

| Event | Level | Message |
| --- | --- | --- |
| Failed login (wrong password, unknown user, …) | Warning | `Failed login for {Email} from {RemoteIp}: {Reason}` |
| Account locked out | Warning | `Login rejected, account locked out for {Email} from {RemoteIp}` |
| Successful login | Information | `Successful admin login for {Email} from {RemoteIp}` |
| Logout (`Logout.cs`) | Information | `Admin logout for {Email} from {RemoteIp}` |
| Password change (`ChangePassword.cs`) | Information | `Admin password changed for {Email} from {RemoteIp}` |

Every successful login is an admin login, because Administrator is the only role. Identity also reports a lockout for each further attempt while the account is still locked, so one lockout can produce several entries. In Grafana, filter for example with `{app="rise"} |= "Failed login"`.

## The client: who is logged in?

### Setup in `Program.cs`

[Client/Program.cs#L52-L79](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Program.cs#L52-L79) registers everything the client needs for auth:

- [L67](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Program.cs#L67): `AddAuthorizationCore()` enables `[Authorize]`, `<AuthorizeView>` and `<AuthorizeRouteView>` in Blazor and registers the `AdministratorsOnly` policy (requires the Administrator role), the same way the server does.
- [L70](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Program.cs#L70): our own `CookieAuthenticationStateProvider` replaces Blazor's default `AuthenticationStateProvider`. Blazor asks it who the current user is.
- [L72](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Program.cs#L72): the same instance is also registered as `IAccountManager`, so the login page and the state provider share one object. After a login, Blazor is told about the new user straight away.
- [L53](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Program.cs#L53) and [L78-L79](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Program.cs#L78-L79): the named `"SecureApi"` `HttpClient` used for login, logout, user info and password change goes through the `CookieHandler`.

### The cookie is sent with every request

[CookieHandler.cs#L17-L24](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieHandler.cs#L17-L24): in the browser, `HttpClient` becomes a `fetch` call. By default, `fetch` does not always send cookies.

- [L20](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieHandler.cs#L20) sets `credentials: include`, so the ASP.NET Identity cookie goes with every request.
- [L21](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieHandler.cs#L21) adds `X-Requested-With: XMLHttpRequest`. With this header, the server answers an unauthenticated call with `401` instead of a redirect to an HTML login page, which the client could not read as JSON.

The cookie itself is set by the server (`HttpOnly`, see [Cookie settings](#cookie-settings)), so JavaScript in the page cannot read or steal it. The client never stores a password or a token.

### Logging in

- **Form** [Login.razor#L22-L62](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/Login.razor#L22-L62): only shown to users who are not logged in (`<NotAuthorized>`). [L33](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/Login.razor#L33) uses the shared FluentValidation validator [Shared/Identity/Accounts/Login.cs#L36-L43](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Shared/Identity/Accounts/Login.cs#L36-L43), so an empty or invalid email is rejected before any request is sent. [L24-L27](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/Login.razor#L24-L27) shows the errors of a failed login.
- **Code-behind** [Login.razor.cs#L14-L22](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/Login.razor.cs#L14-L22): calls `IAccountManager.LoginAsync`. On success, the admin goes back to the page they wanted to open (`returnUrl`) or to the dashboard `/admin`.
- **No open redirect** [Login.razor.cs#L24-L30](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/Login.razor.cs#L24-L30): `returnUrl` comes from the query string, so anyone can put any value in a link. `IsLocalUrl` only accepts relative paths inside the app. A link like `/login?returnUrl=https://evil.example` therefore cannot send the admin to another site after the login.
- **Request** [CookieAuthenticationStateProvider.cs#L39-L63](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L39-L63): posts email and password to `/api/identity/accounts/login`. If the login works, [L52](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L52) calls `NotifyAuthenticationStateChanged`, and every `<AuthorizeView>` and protected page renders again with the new user. If the server cannot be reached, the catch block logs the error and returns an error result instead of crashing the page.
- **Server side, for context** [Server/Endpoints/Identity/Accounts/Login.cs#L16-L64](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Server/Endpoints/Identity/Accounts/Login.cs#L16-L64): the endpoint is anonymous and rate-limited ([L19-L20](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Server/Endpoints/Identity/Accounts/Login.cs#L19-L20)). `PasswordSignInAsync` checks the password with lockout enabled ([L29](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Server/Endpoints/Identity/Accounts/Login.cs#L29)), writes the security log ([L43-L59](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Server/Endpoints/Identity/Accounts/Login.cs#L43-L59)) and sets the cookie on success.

### Turning the cookie into a user in Blazor

[CookieAuthenticationStateProvider.cs#L73-L114](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L73-L114): Blazor calls `GetAuthenticationStateAsync` when it needs to know the user. The client cannot read the `HttpOnly` cookie, so it asks the server.

- [L81](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L81): `GET /api/identity/accounts/info`. This endpoint ([Info.cs#L16-L43](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Server/Endpoints/Identity/Accounts/Info.cs#L16-L43)) requires a valid cookie and returns the email, the claims and the roles of the user. It leaves out the security stamp ([L37-L40](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Server/Endpoints/Identity/Accounts/Info.cs#L37-L40)), which is only needed on the server.
- [L85-L97](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L85-L97): the answer becomes a list of claims. Each role becomes a `ClaimTypes.Role` claim, which is what the `AdministratorsOnly` policy checks. [L93](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L93) skips name, email and role claims in the claim list, so they are never added twice.
- [L99-L101](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L99-L101): a `ClaimsIdentity` **with** an authentication type counts as authenticated.
- [L75-L77](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L75-L77) and [L104-L113](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L104-L113): the default is the anonymous user. A `401`, an unreachable server or an unexpected answer all end as "not logged in", never as "logged in by mistake".

### Logging out

- **Link** [AdminLayout.razor#L97-L100](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Layout/AdminLayout.razor#L97-L100): every admin page has a "Log out" link at the bottom of the sidebar, next to "Change password".
- **Page** [Logout.razor.cs#L8-L14](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/Logout.razor.cs#L8-L14): logs out only when someone is logged in. [Logout.razor#L10-L26](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/Logout.razor#L10-L26) shows "Logging you out…" while the request runs and then offers to go back to the site or to log in again.
- **Request** [CookieAuthenticationStateProvider.cs#L116-L120](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L116-L120): the server deletes the cookie ([Logout.cs#L18-L24](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Server/Endpoints/Identity/Accounts/Logout.cs#L18-L24)), then `NotifyAuthenticationStateChanged` makes Blazor forget the user. The admin pages are no longer reachable without a new login.

## The client: what may the user see?

### Role and policy names are shared with the server

[Shared/Identity/Roles.cs#L8-L11](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Shared/Identity/Roles.cs#L8-L11) (`AppRoles.Administrator`) and [Shared/Identity/Policies.cs#L7-L11](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Shared/Identity/Policies.cs#L7-L11) (`AppPolicies.AdministratorsOnly`) live in `Rise.Shared`. The client pages and the server endpoints use the same constants, so a typo in a role or policy name is a compile error and not a silent security hole.

### Every admin page requires the AdministratorsOnly policy

Each admin page declares the policy it needs at the top of the file, for example:

- [BookingMatrix.razor#L3](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Pages/BookingMatrix.razor#L3) (`/admin`, the dashboard)
- [ManageRooms.razor#L3](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Rooms/ManageRooms.razor#L3) (`/admin/rooms`)
- [Rates.razor#L3](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Rates/Rates.razor#L3) (`/admin/rates`)
- [AdminDetail.razor#L3](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Bookings/AdminDetail.razor#L3) (`/admin/bookings/{id}`)

```razor
@attribute [Authorize(Policy = AppPolicies.AdministratorsOnly)]
```

All 18 pages under `/admin/...` have this attribute: booking matrix, booking list, booking detail, bill, invoices, guests, room types, rooms, amenities, closures, rates, refund policies, extra services, promotion codes, VAT rates, change password, and both email template pages. The guest pages (home, search, room detail, booking flow, payment) have no attribute, because guests book without an account.

### The router enforces the attribute

[App.razor#L1-L13](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/App.razor#L1-L13):

- `CascadingAuthenticationState` ([L1](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/App.razor#L1)) passes the current user to every component.
- `AuthorizeRouteView` ([L5](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/App.razor#L5)) reads the `[Authorize]` attribute of the page before rendering it. If the user is not allowed, it renders `<NotAuthorized>` ([L6-L8](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/App.razor#L6-L8)) instead. The protected page never runs, so it does not even load its data.

### Not logged in vs. wrong role

[RedirectToLogin.razor.cs#L13-L24](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/RedirectToLogin.razor.cs#L13-L24) handles the two cases differently:

- **Not logged in** ([L19-L23](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/RedirectToLogin.razor.cs#L19-L23)): redirect to `/login?returnUrl=<current page>`. `replace: true` replaces the history entry, so the back button does not lead to the blocked page again. After the login, the admin lands on the page they wanted (see [Logging in](#logging-in)).
- **Logged in without the role**: no redirect, otherwise the user would loop between the page and the login. [RedirectToLogin.razor#L1-L4](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/RedirectToLogin.razor#L1-L4) shows "You don't have permission to view this page."

The entry point for the admin is a discreet link in the footer ([Footer.razor#L15-L16](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Layout/Footer.razor#L15-L16)). It goes to `/admin`, not `/login`: a logged-in admin lands on the dashboard straight away, and everyone else is sent to the login page by the mechanism above.

### Showing content depending on the user

`<AuthorizeView>` renders a different part of a page depending on the user, without a separate route:

- [Login.razor#L5-L22](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/Login.razor#L5-L22): a logged-in user sees who they are logged in as instead of the form.
- [Logout.razor#L10-L26](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/Logout.razor#L10-L26): "Logging you out…" while logged in, the "Logged out" message afterwards.

## Authorization is checked on the server

Hiding a page is not enough: the data comes from the API, and the API must check the user too. Being logged in is not enough either: every admin endpoint requires the `AdministratorsOnly` policy (which requires the Administrator role) in its `Configure` method:

```csharp
Policies(AppPolicies.AdministratorsOnly);
```

- **Client** [Client/Program.cs#L87-L175](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Program.cs#L87-L175): every service that calls admin endpoints (bookings, billing, guests, invoices, rates, rate pricing, refund policies, extras, room types, promotion codes, amenities, VAT rates, rooms, closures, email templates) gets its typed `HttpClient` with `.AddHttpMessageHandler<CookieHandler>()`, so the cookie goes with each admin request. The public room search ([L81-L85](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Program.cs#L81-L85)) does not need it.
- **Server** for example [Server/Endpoints/Bookings/Index.cs#L12-L16](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Server/Endpoints/Bookings/Index.cs#L12-L16): `Policies(AppPolicies.AdministratorsOnly)` with the same shared constant. Every endpoint either requires the policy or is explicitly marked `AllowAnonymous()` (e.g. [Rooms/Detail.cs#L20](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Server/Endpoints/Rooms/Detail.cs#L20) for the public room page). FastEndpoints requires a logged-in user by default, so a forgotten line fails closed.
- [Server/Program.cs#L76](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Server/Program.cs#L76) registers the `AdministratorsOnly` policy, and [L198-L199](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Server/Program.cs#L198-L199): `UseAuthentication()` reads the cookie, `UseAuthorization()` checks the policy.

The `[Authorize]` attributes in the Blazor client only hide UI. They are not a security boundary, because anyone can change code that runs in their own browser. Someone who does so can open the page layout of `/admin/rooms`, but every request for data or every change is rejected with `401`/`403`. The server always makes the decision.

## Why the cookie is safe

### The content is encrypted and signed

The cookie does not contain the password or readable user data. It contains an authentication ticket (user id, roles, expiry) that ASP.NET Core encrypts and signs with its Data Protection keys. A user cannot read the ticket, and any change to it makes the signature invalid, so the server rejects it. Nobody can forge a cookie for another user or give themselves the `Administrator` role.

### Cookie settings

We set the cookie options explicitly in `Program.cs` instead of relying on the defaults:

```csharp
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;
    o.Events.OnRedirectToLogin = context => RefuseApiOrRedirect(context, StatusCodes.Status401Unauthorized);
    o.Events.OnRedirectToAccessDenied = context => RefuseApiOrRedirect(context, StatusCodes.Status403Forbidden);
});
```

| Setting | What it does | What it protects against |
| --- | --- | --- |
| `HttpOnly = true` | JavaScript in the page cannot read the cookie | Cookie theft through cross-site scripting (XSS) |
| `SecurePolicy = Always` | The browser only sends the cookie over HTTPS | Reading the cookie on the network (public Wi-Fi, HTTP downgrade) |
| `SameSite = Strict` | The browser only sends the cookie on requests from our own site | Cross-site request forgery (CSRF): another website cannot make the admin's browser call our API |
| `ExpireTimeSpan = 8h` | The session expires after 8 hours without activity | Limits how long a stolen cookie or a forgotten logged-in PC stays usable (the default is 14 days) |
| `SlidingExpiration = true` | Activity renews the 8 hours | An active admin is not logged out in the middle of their work |
| `OnRedirectToLogin` / `OnRedirectToAccessDenied` | A call to `/api/*` without a valid cookie gets a 401, one without the role a 403, instead of a redirect to `/Account/Login` | The redirect would fall back to `index.html` and answer `200 text/html`, so a refused call would look like a success |

The login also creates a session cookie (`isPersistent: false` in `Login.cs`). The browser normally deletes it when it is closed. The 8-hour limit is stored inside the encrypted ticket and checked by the server, so it applies even if a browser keeps the cookie longer.

### HTTPS everywhere

TLS is terminated at the reverse proxy in front of the container. The app reads the original scheme from the `X-Forwarded-Proto` header (`UseForwardedHeaders`), so it knows a request arrived over HTTPS. Outside Development the app also sends an HSTS header (`UseHsts`). After the first visit the browser then only uses HTTPS for our domain, even if someone types or clicks an `http://` link.

### Security headers

A small middleware in `Program.cs` adds these headers to every response (API, static files and `index.html`):

| Header | What it does |
| --- | --- |
| `X-Content-Type-Options: nosniff` | The browser must not guess the file type, so a text file is never run as a script |
| `X-Frame-Options: DENY` | No other site can show our pages in an `<iframe>` (stops clickjacking on the admin pages and "Pay now") |
| `Referrer-Policy: strict-origin-when-cross-origin` | Links to other sites (e.g. Stripe receipts) only send our domain, not the full URL with IDs |
| `Content-Security-Policy` | A whitelist of where the page may load code and files from. Injected script from anywhere else is blocked |

The CSP allows only what the app really uses:

- `default-src 'self'`: everything not listed below (API calls, the planned PWA service worker and manifest) may only come from our own origin.
- `script-src 'self' 'wasm-unsafe-eval'`: our own scripts. Blazor WebAssembly needs `'wasm-unsafe-eval'` to start .NET in the browser.
- `style-src 'self' 'unsafe-inline'`: our CSS and inline `style` attributes. `font-src 'self'`: the site fonts and the Font Awesome webfonts. The fonts (Cormorant Garamond, Inter), Bulma and Font Awesome are self-hosted in `src/Rise.Client/wwwroot/lib/` (with their licenses), so no visitor IP address is sent to Google Fonts or a CDN (GDPR).
- `img-src 'self' data:`: our own images and small inline icons (`data:` URLs in `app.css`).
- `frame-ancestors 'none'`, `object-src 'none'`, `base-uri 'self'`, `form-action 'self'`: no framing, no plugins, and no changed base URL or form targets. `frame-ancestors`, `base-uri` and `form-action` do not fall back to `default-src`, so they have to be listed.
- One exception: the legal PDFs (`GET /api/legal-documents/{id}/pdf`, `Endpoints/Legal/Pdf.cs`) send `frame-ancestors 'self'` and `X-Frame-Options: SAMEORIGIN`, so the `/privacy` and `/terms` pages can show them in an `<iframe>`. Only a page of our own origin may frame them; every other response still refuses all frames.

In Development, a `connect-src` rule additionally allows `ws:`/`wss:` for the `dotnet watch` hot reload, and `/swagger` gets no CSP because the Swagger UI uses inline scripts. Stripe needs no entry, because we redirect to Stripe Checkout and do not load Stripe.js. If we add a new external source later (a CDN, Stripe.js, analytics), it has to be added to the CSP in `Program.cs`, or the browser blocks it. Look for CSP errors in the browser console.

### Why SameSite works for us

The Blazor client and the API are served from the same origin, so every legitimate API call is a same-site request and gets the cookie. A request started by another website does not. This is also why we do not need CORS: no other origin is allowed to call the API with the cookie.

### Passwords and brute force

Identity stores passwords as salted hashes, never in plain text. The hash is in `AspNetUsers.PasswordHash` and uses PBKDF2 with HMAC-SHA512 and 100,000 iterations. Every password gets its own random salt, which is stored in the same value, so equal passwords get different hashes. We do not use a pepper. Login uses `lockoutOnFailure: true`. After 5 failed attempts the account is locked for 5 minutes, which makes guessing the password impractical. On top of that, the built-in ASP.NET Core rate limiter (`AddRateLimiter` in `Program.cs`) limits login to 5 requests per minute per IP, and the anonymous write endpoints (`POST /api/guests`, `POST /api/bookings`, `POST /api/bookings/{id}/checkout-session`, `POST /api/bookings/guest-detail`, `POST /api/promotion-codes/validate`) to 40 per minute per IP. The last two also stop guessing a guest's email or a promotion code. Over the limit the server answers with `429 Too Many Requests`; the client has no special UI for it.

### Swagger only in Development

The Swagger UI and the OpenAPI document (`/swagger`) are only registered in Development (`IsDevelopment()` in `Program.cs`). In deployed environments the full API map is not public.

## What the cookie does not protect against

| Risk | Why | Mitigation |
| --- | --- | --- |
| XSS acting as the user | `HttpOnly` stops the cookie being read, but injected script can still send requests from inside the page | Blazor encodes output by default; the Content-Security-Policy only allows our own scripts (see Security headers) |
| A stolen cookie in use | Logout removes the cookie from the browser, but a copied cookie stays valid until it expires | The 8-hour idle timeout; Identity re-validates the user's security stamp every 30 minutes (a password change invalidates old cookies) |
| Lockout abuse | Anyone who knows the admin email can keep the account locked | Login is rate-limited per IP (5 requests per minute) |

### The keys are shared by every server

The Data Protection keys live in the database (table `DataProtectionKeys`), set up by `AddSharedDataProtection()` in `Rise.Persistence/DataProtection/DataProtectionExtensions.cs` and called from `Program.cs`:

```csharp
services.AddDataProtection()
    .SetApplicationName("rise")
    .PersistKeysToDbContext<ApplicationDbContext>();
```

- All 3 pods read the same keys, so a cookie made by one pod is accepted by the others.
- The keys survive a deploy or a restart, so the admins stay logged in.
- `SetApplicationName` keeps the keys valid whatever the install path of the app.
- ASP.NET Core rotates the keys itself (a new key every 90 days). Old keys stay in the table so older cookies can still be read; don't delete rows by hand, it logs everyone out.
- In Development the database is recreated on every start, so you log in again after each restart, as before.

Without this, each pod kept its own keys in its file system: a deploy logged every admin out, and only the Traefik sticky sessions (`.config/base/README.md`) hid that a cookie didn't work on the other pods.

### The keys are encrypted with a certificate

Whoever can read the `DataProtectionKeys` table could otherwise forge an admin cookie. With a certificate configured, each key is encrypted with it before it is written (`ProtectKeysWithCertificate`), so the table alone is useless: the certificate lives in the cluster's secrets, not in the database.

| Setting (environment variable) | Value |
| --- | --- |
| `DataProtection__Certificate` | the `.pfx` file (certificate + private key) in base64; empty = keys stored unencrypted, as in development and the tests |
| `DataProtection__CertificatePassword` | the password of that `.pfx` |
| `DataProtection__PreviousCertificate`, `DataProtection__PreviousCertificatePassword` | only while renewing: the old certificate, so the keys written with it stay readable |

A certificate that can't be read (bad base64, wrong password, no private key) stops the server at startup instead of silently storing the keys unencrypted.

Make one (ops, once, on any machine with OpenSSL; never commit the files):

```bash
openssl req -x509 -newkey rsa:3072 -sha256 -days 1825 -nodes -subj "/CN=rise-data-protection" -keyout dp.key -out dp.crt
openssl pkcs12 -export -inkey dp.key -in dp.crt -out dp.pfx -passout pass:<a long random password>
base64 -w0 dp.pfx   # -> DataProtection__Certificate
rm dp.key dp.crt dp.pfx
```

Put the same values in staging and production, or one certificate per environment; every pod of one environment must have the same one.

**Losing or replacing the certificate** makes the stored keys unreadable: nothing breaks, but every admin is logged out once and new keys are made. To renew without that, set the new certificate as `DataProtection__Certificate` and the old one as `DataProtection__PreviousCertificate`. Keep the old one for **at least 90 days**: the key in use was encrypted with the old certificate and stays in use until it expires (keys live 90 days), only the next key is encrypted with the new one. Then remove `DataProtection__PreviousCertificate`.

## Known limitations

- The Data Protection keys are only encrypted when `DataProtection__Certificate` is set. Without it (development, the local Docker deployment by default) they are stored as plain XML in the table.

## Tests

The bUnit tests render pages with a fake user via `this.AddAuthorization()`:

- [LogoutShould.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/tests/Rise.Client.Tests/Identity/LogoutShould.cs): logs out a logged-in admin ([L14-L23](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/tests/Rise.Client.Tests/Identity/LogoutShould.cs#L14-L23)), does nothing when already logged out ([L25-L34](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/tests/Rise.Client.Tests/Identity/LogoutShould.cs#L25-L34)) and shows the waiting message ([L47-L56](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/tests/Rise.Client.Tests/Identity/LogoutShould.cs#L47-L56)).
- [AdminLayoutShould.cs#L11-L19](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/tests/Rise.Client.Tests/Layout/AdminLayoutShould.cs#L11-L19): the admin sidebar links to the logout page.
- The admin page tests log in a fake administrator first, e.g. [AmenitiesPageShould.cs#L23](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/tests/Rise.Client.Tests/Amenities/AmenitiesPageShould.cs#L23): `SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly)`.

## Summary

| Requirement | Where you can see it |
| --- | --- |
| The client knows who is logged in | `CookieAuthenticationStateProvider` asks `/api/identity/accounts/info` and builds the claims ([L73-L114](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieAuthenticationStateProvider.cs#L73-L114)) |
| Login and logout | [Login.razor.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/Login.razor.cs#L14-L22), [Logout.razor.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/Logout.razor.cs#L8-L14), state change via `NotifyAuthenticationStateChanged` |
| The cookie goes with every admin request | `CookieHandler` ([L17-L24](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/CookieHandler.cs#L17-L24)) on every admin `HttpClient` |
| The cookie is safe | Encrypted ticket, `HttpOnly`, `Secure`, `SameSite=Strict`, 8-hour sliding expiry (see [Cookie settings](#cookie-settings)) |
| Admin pages need the Administrator role | `@attribute [Authorize(Policy = AppPolicies.AdministratorsOnly)]` on all 18 `/admin` pages, enforced by `AuthorizeRouteView` ([App.razor](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/App.razor#L5-L9)) |
| Unauthenticated users are sent to the login and back | `RedirectToLogin` + `returnUrl` ([L13-L24](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/RedirectToLogin.razor.cs#L13-L24)), checked against open redirects ([Login.razor.cs#L24-L30](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/Login.razor.cs#L24-L30)) |
| UI depends on the user | `<AuthorizeView>` in [Login.razor](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/Login.razor#L5-L22) and [Logout.razor](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Client/Identity/Logout.razor#L10-L26) |
| The server checks again | `Policies(AppPolicies.AdministratorsOnly)` on the endpoints ([Bookings/Index.cs](https://github.com/emiledeloof/rise-dev-group-4/blob/aa195d69823d77dac179cb91251ff798e64d134a/src/Rise.Server/Endpoints/Bookings/Index.cs#L12-L16)) |
| Brute force is slowed down | Lockout after 5 failed attempts and 5 login requests per minute per IP (see [Passwords and brute force](#passwords-and-brute-force)) |
