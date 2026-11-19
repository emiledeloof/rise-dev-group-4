# Authentication & Authorization: Hardening Suggestions

Status: suggestions, not yet implemented (review of 2026-11-13).

## Current state

- **Authentication**: ASP.NET Identity with a session cookie (`Endpoints/Identity/Accounts/Login.cs`, `lockoutOnFailure: true`). The Blazor client reads its state from `/api/identity/accounts/info` (`Client/Identity/CookieAuthenticationStateProvider.cs`). `CookieHandler` sends the cookie along with requests.
- **Authorization**: enforced per endpoint on the server. Admin endpoints use `Roles(AppRoles.Administrator)`. The public booking flow uses `AllowAnonymous()`. Client-side `[Authorize(Roles = ...)]` only hides UI and is **not** a security boundary.
- **Users**: one role (`Administrator`) and one seeded admin (`admin@example.com`). There is no self-registration.

What already works well: every admin endpoint is role-protected, the Stripe webhook verifies `Stripe-Signature`, and the booking confirmation looks bookings up by the Stripe session ID (which can't be guessed) instead of the booking ID.

---

## Priority 1: before go-live

### 1. Rate-limit login and anonymous write endpoints
Lockout (5 failed attempts → 5 min) is on, but anyone can use it to keep the real admin locked out. The anonymous endpoints `POST /api/guests`, `POST /api/bookings` and `POST /api/bookings/{id}/checkout-session` can be scripted to fill the database.

- Use the built-in `AddRateLimiter` / `UseRateLimiter`.
- Login: e.g. 5 requests per minute per IP.
- Anonymous writes: e.g. 40 requests per minute per IP.
	- should be implemented but not with ui detailing just give back a 429
	- done

### 2. Configure the auth cookie explicitly
`Program.cs` currently relies on the defaults. Add:

```csharp
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.SameSite = SameSiteMode.Strict; // client and API share one origin; main CSRF defence
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;
});
```
	- already added

### 3. Stronger password policy (done: ≥12 chars, digit, special char)
Identity's default minimum length is 6. For admin accounts, set `options.Password.RequiredLength = 12` in `AddIdentity(...)`. The seeded password must be updated to match.
	- alread done
	
### 3.1 change password for the Admin
As an admin i want to be able to change my password and get information about the security requirements to easily change my password.
	- done

### 4. Keep the seeded admin out of real environments
`docker-compose.prod.yml` defaults to `Database__Seed=false`, which is correct. **Verify the Kubernetes/staging manifests too.** If they seed, `admin@example.com / Rise-Admin-2026!` works on a public URL. Long term: create the first admin from a secret or env var (one-time bootstrap) instead of a hard-coded password.
	- admin credentials should be moved in the appsettings
	- done: `DbSeeder` reads `Database:Admin:Email`/`Password`, only set in `appsettings.Development.json`; prod compose has no default, so seeding fails without `SEED_ADMIN_*`
### 5. Protect or disable Swagger in production
`UseSwaggerGen()` runs in every environment, so anyone can read the full API map. Enable it only in Development, or put it behind the admin role.
	- done
---

## Priority 2: soon

### 6. Stop starting checkouts by booking ID alone
`POST /api/bookings/{BookingId}/checkout-session` is anonymous and accepts any booking ID. Booking IDs are sequential ints, so anyone can start a checkout for another guest's unpaid booking. No data leaks, but it should be closed. Have `POST /api/bookings` return a random token (or require the guest email) and check it on the checkout call.
	- more explanation needed 
### 7. Security headers
- `UseHsts()` outside Development.
- `X-Content-Type-Options: nosniff`
- `X-Frame-Options: DENY` / CSP `frame-ancestors 'none'`
- `Referrer-Policy: strict-origin-when-cross-origin`
- A Content-Security-Policy. Set it up early with the planned PWA in mind (Blazor WASM needs `'wasm-unsafe-eval'`).
	- more information needed but seems usefull

### 8. Trust only the real proxy for forwarded headers
`KnownIPNetworks.Clear()` / `KnownProxies.Clear()` accepts `X-Forwarded-For` from anyone. Once rate limiting (point 1) keys on client IP, anyone could fake their IP. Restrict it to the ingress or cluster network.
	- dont know
### 9. One central admin policy
`AppPolicies.AdministratorsOnly` exists but is never registered (`AddPolicy`) or used. Either:
- register it and use `Policies(AppPolicies.AdministratorsOnly)` on the server and `[Authorize(Policy = ...)]` on the client, instead of repeating `Roles(AppRoles.Administrator)` about 50 times (adding a role like "Reception" later becomes a one-line change), or
- delete it.
	- should be implemented

---

## Priority 3: nice to have

### 10. Endpoint access test
Add an integration test (FastEndpoints testing) that lists all endpoints. It fails when an endpoint is neither `AllowAnonymous` nor role/policy-protected, unless the endpoint is on an explicit allowlist. That stops a new endpoint from shipping accidentally open.
	- should be implemented
### 11. Login logging and 2FA
- Log failed logins, lockouts and successful admin logins via Serilog/Loki.
	- should be done
- Enable TOTP 2FA for admins. `Login.cs` already handles `TwoFactorCode` / `TwoFactorRecoveryCode`.
	- wont be done
### 12. Delete or start using `ISessionContextProvider`
It is registered (`HttpContextSessionProvider`) but no service in `Rise.Services` calls it. Remove it, or use it, e.g. for an audit trail of who cancelled or refunded a booking.
	- already done
---

## Suggested first step
Points **1, 2, 4 and 5** are small changes that close the most realistic risks.
