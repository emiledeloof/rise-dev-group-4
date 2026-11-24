# API data fetching: no over- or underfetching

Every endpoint returns the data its caller shows, and nothing else. This page explains the rules we follow and the audit we did.

| Term | Meaning | Why it matters |
| --- | --- | --- |
| **Overfetching** | The endpoint sends more fields or rows than the page uses. | Slower pages on mobile, more load on the database, and private data (address, phone, payments) leaves the server for no reason. |
| **Underfetching** | The endpoint sends too little, so the page needs extra calls or misses data. | More round trips, or a page that silently shows nothing. |
| **Duplication** | The same value is sent twice under different names. | Bigger responses and two sources of truth. |

## The rules

1. **One DTO per use case, not one per entity.** A booking has several shapes in `Rise.Shared/Bookings/BookingDto.cs`:

   | DTO | Used by | Contains |
   | --- | --- | --- |
   | `Index` | Admin booking list | One row per booking: number, dates, guest name, total, room numbers, status |
   | `AdminDetail` | Admin booking detail page | Everything, including address, refund rules and payments |
   | `Summary` | Popup of the booking matrix | Only the facts the popup shows |
   | `Detail` | Public confirmation and cancel page | Guest email, lean rooms, `IsPaid` |
   | `GuestDetail` | Public guest booking page | No private admin data |

   Before adding a field to a DTO, check that the client reads it. If a new page needs a different shape, add a new DTO instead of reusing a big one.

2. **Project on the server.** Services `Select` into the DTO inside the EF query and use `AsNoTracking()`. The database returns only the needed columns, and no entity graph is loaded. See `BookingService.GetSummaryAsync` and `GetIndexAsync`.

3. **Page every list that grows.** The lists that grow (bookings, guests, invoices, rates and the public room list) take `Skip`/`Take` (`QueryRequest.SkipTake`, 20 rows by default) and return the total count, so the client loads one page at a time. The public room list also caps `Take` at 20 in its validator, so an anonymous caller can't load the whole table. Small admin lists (room types, amenities, extra services, promotion codes, room closures, admin rooms) are loaded in full.

4. **Allow "totals only".** `GET /api/rooms?take=0` returns no rooms, only `TotalCount` and `TotalCapacity`. The search bar uses it to cap the number of rooms and guests.

5. **Mutations return the minimum.** Create endpoints return `Id` + `Name`. Edit and toggle endpoints return a bare `Result`. The exception is billing: the billing mutations return the whole bill on purpose, so the page does not need a second call (no underfetching).

6. **Public endpoints get extra care.** Anonymous endpoints (checkout session, guest detail) use their own lean DTOs, so no admin or private data can leak.

## Audit (ticket RI2627G12-767)

We checked all endpoints in `src/Rise.Server/Endpoints` against the fields the Blazor client actually reads, and fixed these gaps:

| # | Kind | Endpoint | Problem | Fix |
| --- | --- | --- | --- | --- |
| 1 | Underfetch (bug) | `GET /api/rooms?take=0` | The validator only allowed 1–20, so the search bar got a 400 and never loaded its limits. | The validator now allows 0 (totals only). |
| 2 | Overfetch | `GET /api/bookings/{id}` from the matrix popup | The popup loaded the full admin detail but showed only a few fields. | New `GET /api/bookings/{id}/summary` with `BookingDto.Summary`. |
| 3 | Overfetch | `GET /api/rooms` from the Rates page | It loaded descriptions, photos and prices just for the room type names, and stopped at 20. | Already fixed on main in #72 (the page uses the room type index). This PR only adds a comment there. |
| 4 | Overfetch + privacy | `GET /api/bookings/checkout-session/{id}` (anonymous) | It sent the guest's name and phone, internal ids, and payment amounts. | Lean `GuestDto` (email only), `ConfirmationRoomDto`, `IsPaid` instead of the payment list. |
| 5 | Overfetch | `POST /api/bookings/guest-detail` | It reused the full room DTO. | Lean `GuestRoomDto`. |
| 6 | Duplication | `GET /api/rooms` | `TotalRooms` was a copy of `TotalCount`. | Removed. |
| 7 | Overfetch | `POST /api/rates` | It echoed the whole rate with its services. | Returns `Id` + `Name` only. |
| 8 | Duplication | `GET /api/identity/accounts/info` | `Claims` repeated the email and the roles, and leaked the security stamp. | Those claims are left out. |
| 9 | Unused fields | `GET /api/bookings`, `GET /api/invoices` | `GuestEmail` and `StripeInvoice` were never read by the client. | Removed. Searching bookings by email still works, because it happens on the server. |
| 10 | Overfetch + privacy | `POST /api/promotion-codes/validate` (anonymous) | It sent the discount type, the value of the code and a total the checkout computes itself. | Returns `Code` + `DiscountAmount` only. |

## Code examples

The links point to commit `976949d`, so the line numbers stay correct when the code changes later.

| What | Link |
| --- | --- |
| Lean DTO for the matrix popup (overfetching) | [BookingDto.cs#L359-L383](https://github.com/emiledeloof/rise-dev-group-4/blob/976949d843b44dba6fa2e7764a9522136ea0092d/src/Rise.Shared/Bookings/BookingDto.cs#L359-L383) |
| Server-side projection with `Select` + `AsNoTracking()` | [BookingService.cs#L400-L442](https://github.com/emiledeloof/rise-dev-group-4/blob/976949d843b44dba6fa2e7764a9522136ea0092d/src/Rise.Services/Bookings/BookingService.cs#L400-L442) |
| Public confirmation DTO with `IsPaid` instead of the payment list (overfetching + privacy) | [BookingDto.cs#L58-L82](https://github.com/emiledeloof/rise-dev-group-4/blob/976949d843b44dba6fa2e7764a9522136ea0092d/src/Rise.Shared/Bookings/BookingDto.cs#L58-L82) |
| Lean guest and room DTOs of the confirmation page | [BookingDto.cs#L133-L161](https://github.com/emiledeloof/rise-dev-group-4/blob/976949d843b44dba6fa2e7764a9522136ea0092d/src/Rise.Shared/Bookings/BookingDto.cs#L133-L161) |
| Totals only with `take=0` (underfetching) | [RoomRequest.cs#L13-L37](https://github.com/emiledeloof/rise-dev-group-4/blob/976949d843b44dba6fa2e7764a9522136ea0092d/src/Rise.Shared/Rooms/RoomRequest.cs#L13-L37) |
| Server-side paging of the booking list | [BookingService.cs#L912-L916](https://github.com/emiledeloof/rise-dev-group-4/blob/976949d843b44dba6fa2e7764a9522136ea0092d/src/Rise.Services/Bookings/BookingService.cs#L912-L916) |

## Checking a new endpoint

- Does the page read every field of the response? If not, slim the DTO or add a use-case DTO.
- Does the page need a second call for data it always shows? Then the response is too small.
- Is the query projected with `Select` + `AsNoTracking()` and paged?
- Is the endpoint anonymous? Then make sure no private or admin data is in the DTO.
