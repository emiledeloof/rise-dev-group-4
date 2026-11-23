# Authentication

This page explains how users log in to RISE, how the session cookie works and why it is safe.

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
});
```

| Setting | What it does | What it protects against |
| --- | --- | --- |
| `HttpOnly = true` | JavaScript in the page cannot read the cookie | Cookie theft through cross-site scripting (XSS) |
| `SecurePolicy = Always` | The browser only sends the cookie over HTTPS | Reading the cookie on the network (public Wi-Fi, HTTP downgrade) |
| `SameSite = Strict` | The browser only sends the cookie on requests from our own site | Cross-site request forgery (CSRF): another website cannot make the admin's browser call our API |
| `ExpireTimeSpan = 8h` | The session expires after 8 hours without activity | Limits how long a stolen cookie or a forgotten logged-in PC stays usable (the default is 14 days) |
| `SlidingExpiration = true` | Activity renews the 8 hours | An active admin is not logged out in the middle of their work |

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
- `style-src 'self' 'unsafe-inline' https://fonts.googleapis.com https://cdn.jsdelivr.net https://cdnjs.cloudflare.com`: our CSS, inline `style` attributes, the Google Fonts CSS and the Bulma (jsDelivr) and Font Awesome (cdnjs) stylesheets imported by `app.css`. `font-src` allows `fonts.gstatic.com` and `cdnjs.cloudflare.com` (Font Awesome webfonts).
- `img-src 'self' data:`: our own images and small inline icons (`data:` URLs in `app.css`).
- `frame-ancestors 'none'`, `object-src 'none'`, `base-uri 'self'`, `form-action 'self'`: no framing, no plugins, and no changed base URL or form targets. `frame-ancestors`, `base-uri` and `form-action` do not fall back to `default-src`, so they have to be listed.

In Development, a `connect-src` rule additionally allows `ws:`/`wss:` for the `dotnet watch` hot reload, and `/swagger` gets no CSP because the Swagger UI uses inline scripts. Stripe needs no entry, because we redirect to Stripe Checkout and do not load Stripe.js. If we add a new external source later (a CDN, Stripe.js, analytics), it has to be added to the CSP in `Program.cs`, or the browser blocks it. Look for CSP errors in the browser console.

### Why SameSite works for us

The Blazor client and the API are served from the same origin, so every legitimate API call is a same-site request and gets the cookie. A request started by another website does not. This is also why we do not need CORS: no other origin is allowed to call the API with the cookie.

### Passwords and brute force

Identity stores passwords as salted hashes, never in plain text. The hash is in `AspNetUsers.PasswordHash` and uses PBKDF2 with HMAC-SHA512 and 100,000 iterations. Every password gets its own random salt, which is stored in the same value, so equal passwords get different hashes. We do not use a pepper. Login uses `lockoutOnFailure: true`. After 5 failed attempts the account is locked for 5 minutes, which makes guessing the password impractical. On top of that, the built-in ASP.NET Core rate limiter (`AddRateLimiter` in `Program.cs`) limits login to 5 requests per minute per IP, and the anonymous write endpoints (`POST /api/guests`, `POST /api/bookings`, `POST /api/bookings/{id}/checkout-session`, `POST /api/bookings/guest-detail`, `POST /api/promotion-codes/validate`) to 40 per minute per IP. The last two also stop guessing a guest's email or a promotion code. Over the limit the server answers with `429 Too Many Requests`; the client has no special UI for it.

### Authorization is checked on the server

Being logged in is not enough to use the admin API. Every admin endpoint requires the `AdministratorsOnly` policy (which requires the Administrator role) in its `Configure` method:

```csharp
Policies(AppPolicies.AdministratorsOnly);
```

Public endpoints are marked `AllowAnonymous()`. The `[Authorize]` attributes in the Blazor client only hide UI. They are not a security boundary, because anyone can change code that runs in their own browser. The server always makes the decision.

### Swagger only in Development

The Swagger UI and the OpenAPI document (`/swagger`) are only registered in Development (`IsDevelopment()` in `Program.cs`). In deployed environments the full API map is not public.

## What the cookie does not protect against

| Risk | Why | Mitigation |
| --- | --- | --- |
| XSS acting as the user | `HttpOnly` stops the cookie being read, but injected script can still send requests from inside the page | Blazor encodes output by default; the Content-Security-Policy only allows our own scripts (see Security headers) |
| A stolen cookie in use | Logout removes the cookie from the browser, but a copied cookie stays valid until it expires | The 8-hour idle timeout; Identity re-validates the user's security stamp every 30 minutes (a password change invalidates old cookies) |
| Lockout abuse | Anyone who knows the admin email can keep the account locked | Login is rate-limited per IP (5 requests per minute) |

## Known limitations

- Data Protection keys are not configured. By default they are stored in the container's own file system, so they are lost whenever the container is recreated (every deploy), which logs out all admins. With several replicas, each one has its own keys and a cookie from one replica is rejected by another. Persisting the keys in a shared place (for example the database or a mounted volume) fixes both.
