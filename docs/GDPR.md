# GDPR checklist

What to keep in mind when you add or change a feature that touches personal data. Written for developers and for the AI tools they use: read it before you change guests, bookings, payments, e-mails, logs, the client's third-party assets or anything public.

The site is a hotel in the EU, so the GDPR applies to every guest. Guests do not have accounts: the public booking flow is anonymous, only administrators log in (see `AUTHENTICATION.md`).

## 1. What personal data we hold

| Data | Where | Why |
|------|-------|-----|
| Guest name, email, phone, address (street, line 2, country) | `Domain/Guests/Guest.cs`, `GuestAddress` | to book, to contact, to invoice |
| Name, phone and address typed for a booking | `Booking.BilledName`, `BilledAddressLine1/2`, `BilledCountry`, `ContactPhone` (`Booking.RecordBooker`) | the customer on its bill (VAT directive 2006/112/EC art. 226(5)), reaching the person who booked |
| Booking access token + language | `Booking.AccessToken`, `Booking.Language` | the guest opens their booking from the e-mail link |
| Payments | `Payment`, Stripe Checkout (`Services/Payments/`) | Stripe receives the guest email (`CustomerEmail`) and only ids in `Metadata` |
| Admin users | ASP.NET Identity tables, `Domain/Admins/Admin` | login to the admin area |
| Logs | Serilog: console, `Logs/` files (14 files kept, 10 in Kubernetes), Loki in the cluster | debugging |
| Traces and metrics | OpenTelemetry (`Server/Telemetry/TelemetryExtensions.cs`), sent over OTLP to the collector in the cluster, only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set | debugging, performance |
| E-mails | SMTP (`Services/Email/`) | booking confirmation, cancellation, refund decision, payment link sent by the admin, review request |
| Guest reviews: the name the guest chose, rating, text, language of the booking, linked to the booking | `Domain/Reviews/Review` (`BookingId`, `Source = Direct`) | the guest shares the stay on our website, with consent |

Anything new on this list needs a reason (a purpose), a retention period and a line in the privacy statement.

## 2. Rules for code

### Collect and expose only what is needed (art. 5(1)(c), art. 25)
- An **anonymous endpoint** returns a lean DTO made for that page, never an admin DTO. No phone, no address, no internal ids, no other guest's data. See `API-DATA-FETCHING.md` (rule 6).
- An endpoint is `Policies(AppPolicies.AdministratorsOnly)` unless the public booking flow really needs it. The tests in `tests/Rise.Services.Tests/Security/` list every public endpoint; adding one there must be a deliberate choice.
- Error messages must not reveal whether a person exists: no email in a 409, the same `NotFound` for "unknown" and "wrong email/token" (see `BookingService.GetGuestDetailAsync`).
- `[Authorize]` in the Blazor client only hides UI. The server is the only security boundary.

### Anonymous input never changes existing data (art. 5(1)(d) accuracy, art. 32 integrity)
- The booking form proves nobody owns the email. Booking with an email that already belongs to a guest attaches the booking to that guest **without** changing their name, phone or address (`BookingService.GetOrCreateGuestAsync`).
- Anything anonymous that reads or changes a booking needs the access token **and** the email, compared on the server.

- What was typed on the form is kept **on the booking** (`Booking.RecordBooker`), not on the guest: the bill must name the customer of that booking, and the admin must reach the person who booked. A record of what was given at booking time stays accurate even if the person moves later (it is a record of that booking).
- `Booking.KeepGuestForBilling()` only fills an empty copy (older bookings). Never copy the guest over what was typed for a booking: it would put the first booker of the email on someone else's bill.
- Admin screens and e-mails show `Booking.ContactName` / `ContactPhoneOrGuest` / `ContactAddress` (in EF queries: the same rule written out). Once the guest is erased they show the erased guest: the copy kept for the bill may only be used for the bill.

### One email = one guest
- The unique index on `Guest.Email` is what lets us find every piece of data of a person for an access or erasure request. Do not create a guest per booking.
- The email is always stored trimmed and in lower case (`Guest.NormalizeEmail`, used by the `Email` setter), and every lookup by email uses the same method. PostgreSQL compares text with case, so this is what makes `Jan@Example.com` and `jan@example.com` one guest. The check constraint `CK_Guest_Email_LowerCase` makes the database refuse anything else, even raw SQL.
- Never compare a guest email with `ToLower()` on the column or with the raw input: call `Guest.NormalizeEmail` on the input and compare with `==`, which also uses the unique index.
- The migration `NormalizeGuestEmail` merged the guests that only differed by case into the oldest one. A merge is irreversible: before writing another one, check the duplicates on staging and production first.
- Do **not** merge `jan+hotel@gmail.com` with `jan@gmail.com`, and do not drop dots in Gmail addresses: at other providers those are different mailboxes, so this would mix the data of two people.

### Erasure, not deletion (art. 17)
- A guest's personal data is erased with `Guest.Anonymize()` (admin endpoint `DELETE /api/guests/{guestId}/personal-data`): name and email replaced, phone and street cleared, country kept. The row and its bookings stay, so the statistics and the bills still add up.
- Never `Remove` a guest: `EntityBeforeSaveTrigger` turns it into a soft delete and every personal field stays in the database.
- Settled bills keep their `Billed*` copy: accounting law requires bills to be kept for 10 years (art. 17(3)(b) GDPR, a legal obligation). Code that shows a bill reads the copy first, then the guest.
- What was typed for a booking is erased with the guest (`Booking.ForgetBooker`): the phone always (it is not on a bill), the name and address unless the bill of that booking must be kept (settled, open with rooms, or money paid).
- Every new field holding personal data must be cleared by `Anonymize()` too, or have a documented reason to stay. Add it to the anonymization tests.
- Code that sends e-mails must send nothing to an erased guest (see `Guest.IsAnonymizedEmail` in `SmtpEmailService`).
- The review request e-mail (`ReviewRequestService`, run daily by `ReviewRequestWorker`) asks the guest of a stay that is over, fully paid and settled to review it, once per booking (`Booking.ReviewRequestSentAt`), with the link to their booking page; it never goes to an erased guest or for a stay that already has a review. It is service mail about the guest's own stay (legitimate interest, art. 6(1)(f)), not marketing: no tracking, no newsletter, and it can be turned off with `ReviewRequests:Enabled`. The log keeps only the booking number.

### Logs (art. 5(1)(c), art. 32)
- Log ids and booking numbers, never a name, email, phone, address, token or payment detail.
- Mark personal fields of request/DTO classes with `[LogMasked]` (Destructurama) so structured logging masks them. New request classes with personal data need it too.
- Logs are kept for 14 files locally, 10 in Kubernetes, plus Loki: keep that in mind before logging anything new.
- Traces must not hold personal data either: only `/api` requests are traced (a page url like `/booking/details/{token}` holds the guest's secret), the instrumentation replaces query string values with `Redacted` (e.g. `?searchTerm=`), request and response bodies are never recorded, and Npgsql records the SQL text with `$1` placeholders, never the parameter values. Don't put a token, e-mail or name in an `/api` path segment, don't add tags with personal data to a span, and don't turn the query redaction off. Metrics only carry the route template (`/api/content/{pageKey}`), never values. See `OBSERVABILITY.md`.

### Third parties (art. 28, art. 44)
- Every external host that the browser or the server talks to receives personal data (at least the visitor's IP). Serve fonts, CSS, scripts and images from our own origin (`wwwroot/lib/`), never from a CDN, Google Fonts or a hotlinked image, and keep the CSP in `Server/Program.cs` at `'self'` for scripts, styles and fonts and at `'self' data:` for images.
- Google reviews (`Domain/Reviews`): the server (never the browser) calls the Google Places API and stores a copy of the reviews: the author's display name, their Google Maps profile URL, the text, rating, language and date. Nothing about our visitors is sent. Each sync replaces the previous copy and hard-deletes the shown reviews Google no longer returns, so a review removed on Google disappears from our database too. Google returns at most five reviews, so a missing review may only be left out for now: a review the admin hid is then redacted (`Review.Redact()`) instead of deleted, so it comes back hidden (with fresh content) if Google returns it again, and it is not listed on `/admin/reviews` while redacted. We do **not** store or show the author's profile photo: hotlinking it would send every visitor's IP to Google without consent, and Google's terms forbid caching it, so `ReviewCard` always shows the initial. The profile URL is a plain link (`rel="noopener noreferrer nofollow"`), so Google is only contacted when a visitor clicks it. Google must be listed as a source of these reviews in the privacy statement. Admins choose which reviews are shown on `/admin/reviews` (hiding one only flips `IsPublished`). Deleting a review redacts and soft-deletes it (`Review.Redact()`), a Google review and a direct one alike: the author's name and the text are replaced by `[deleted]`, the profile URL and language are cleared, and only the `ExternalId` or the `BookingId` (with the rating and date) stays, so the sync does not add a Google review again and a guest can't review the same stay again. The sync never fills it again with Google content and keeps the redacted row even when Google leaves the review out, so a deleted review never comes back. The review always stays on Google; only its author can remove it there.
- Guest reviews (`Review.ForStay`, `POST /api/reviews/guest`): the guest writes them on the booking page, with the token **and** the email like every anonymous booking action, only from the check-out day (estate time) for a stay that is fully paid and not cancelled, one per booking (unique index on `BookingId`), no editing. The guest picks the name that is shown (the first name is enough) and must tick the consent to publish (art. 6(1)(a)); the request refuses a review without it. A guest review is hidden (`IsPublished = false`) until an admin publishes it on `/admin/reviews`, which shows the booking number. The name and the text are `[LogMasked]`, the log only keeps the booking and review ids. Retention: until the admin deletes it (the name and the text are redacted at once, the soft-deleted row keeps only the booking, rating and date so the guest can't send a new review of that stay, e.g. after an abusive one) or the guest is erased: `GuestService.DeletePersonalDataAsync` hard-deletes the reviews of the guest's bookings, the redacted ones too, with `ExecuteDelete`, in the same transaction as the erasure, so no soft deleted row keeps the text. Withdrawing consent = asking us to delete the review. The privacy statement must mention these reviews.
- Stripe and the SMTP provider are processors: send them only what they need (Stripe gets the email and ids, nothing else in `Metadata`). A new processor must be added to the privacy statement.
- Azure AI Translator (`Services/Translation`): the server (never the browser) sends the subject and body of an email template, or the saved texts of a content manager page, to Microsoft when the admin clicks "Translate to other languages". Both hold only the admin's text (templates also placeholders like `{GuestName}`), never guest data, so nothing about guests or visitors leaves our system; keep it that way and never translate a filled-in email. The key lives in user secrets / `Translator__ApiKey`, never in appsettings.
- No analytics, trackers, maps or video embeds without a consent banner and a line in the privacy statement.

### Cookies and browser storage
- The only cookie is the admin auth cookie (`HttpOnly`, `Secure`, `SameSite=Strict`), strictly necessary, so no consent banner is needed. A new cookie or tracking storage changes that.
- The guest's booking progress (`Client/Bookings/BookingDraft.cs`) is kept in the `sessionStorage` of the browser tab (`SessionStorageBookingDraftStore`, key `rise.bookingDraft`), so a reload or a detour to another page doesn't lose it. It is strictly necessary for the booking the guest asked for (no consent banner) and never leaves the browser. Only the stay, the picked rooms and extras, the promotion code, the remarks and the fields of the guest form are stored (`BookingDraftSnapshot`, an allow list); never a card number or security code (the card is only typed on Stripe's page). It is removed as soon as the booking is saved ("Pay now", before the redirect to Stripe or the confirmation page), when the stay's check-in has passed, and by the browser when the tab is closed, so a shared computer, another device or a private window sees nothing. Don't move it to `localStorage` or a cookie. The admin flows (price simulation, manual booking) stay in memory only and remove the guest's progress of that tab.

### Secrets and test data
- No real passwords, keys or connection strings in git: user-secrets in Development, environment variables elsewhere (see `CLAUDE.md`). The dev admin password in `appsettings.Development.json` is for local use only.
- Demo guests are seeded in Development only. Never copy production data into dev or test databases; use fake people (`example.com` emails).

## 3. Before you open a PR that touches personal data

- [ ] New personal field? Purpose, retention, cleared by `Anonymize()`, `[LogMasked]`, privacy statement.
- [ ] New endpoint? Admin-only unless public is needed; lean DTO; no existence oracle in errors; security tests updated.
- [ ] Anonymous input? It cannot change or read someone else's data without token + email.
- [ ] Logs? No personal data in messages or properties.
- [ ] New external host or processor? Self-host it or document it; CSP unchanged or justified.
- [ ] Tests cover the privacy rule, not only the happy path (wrong email, wrong token, erased guest).

## 4. Open items

- **Checkout session without token**: `BookingRequest.CreateCheckoutSession` only takes a `BookingId`, so it must require the booking `AccessToken` too, and answer `NotFound` when it does not match. The confirmation response should only hold what the page shows.
- **Privacy statement**: `Pages/Privacy.razor` is a placeholder. It needs: data collected, purposes, legal bases, retention, recipients (Stripe, SMTP, hosting), the Google reviews we show, the guest reviews (consent, shown name, deleted on request), guest rights and a contact. Link it, with the terms, under the booking button.
- **Retention**: no automatic purge yet of guests whose last booking is older than the legal period.
- **Right of access / portability (art. 15, 20)**: no export of a guest's data yet. When answering by hand: a booking made with the guest's email may hold what **someone else** typed (a partner sharing the email, or someone using it on purpose). Those are that other person's data: leave them out or redact them (art. 15(4), EDPB Guidelines 01/2022, case by case).
