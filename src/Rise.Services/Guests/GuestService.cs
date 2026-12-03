using Microsoft.EntityFrameworkCore;
using Rise.Domain.Guests;
using Rise.Persistence;
using Rise.Shared.Common;
using Rise.Shared.Guests;
using Serilog;

namespace Rise.Services.Guests;

/// <summary>
/// Server-side implementation of <see cref="IGuestService"/>.
/// Handles business logic, domain entity instantiation, and database persistence.
/// Directly accesses <see cref="ApplicationDbContext"/> following project architecture (no repository abstraction).
/// </summary>
/// <param name="dbContext">The EF Core database context injected via dependency injection.</param>
public class GuestService(ApplicationDbContext dbContext) : IGuestService
{
    /// <summary>
    /// Creates a new guest in the database after verifying business constraints.
    /// </summary>
    /// <param name="request">Validated input data containing guest details and address.</param>
    /// <param name="ctx">Cancellation token for aborting the operation.</param>
    /// <returns>
    /// A <see cref="Result{T}"/> containing <see cref="GuestResponse.Create"/> with the new Guest ID,
    /// or <see cref="ResultStatus.Conflict"/> if the email is already in use.
    /// </returns>
    public async Task<Result<GuestResponse.Create>> CreateAsync(GuestRequest.Create request, CancellationToken ctx = default)
    {
        // 1. Business constraint check: Check for existing guest with the same email.
        // A unique index is defined in GuestConfiguration; checking beforehand prevents raw database exceptions.
        // same form as the stored email, else JAN@example.com would pass the check and break the unique index
        var emailNormalized = Guest.NormalizeEmail(request.Email);
        if (await dbContext.Guests.AnyAsync(g => g.Email == emailNormalized, ctx))
        {
            // ! no email in the message nor the log, it would tell who is a guest and keep personal data in the logs
            Log.Warning("A guest with this email already exists.");
            return Result.Conflict("A guest with this email already exists.");
        }

        // 2. Instantiate Value Object: GuestAddress encapsulates and validates address fields via Guard.Against.
        var address = new GuestAddress(
            request.AddressLine1,
            request.AddressLine2,
            request.Country
        );

        // 3. Compose full name from first and last name.
        var fullName = $"{request.FirstName.Trim()} {request.LastName.Trim()}";

        // 4. Instantiate Domain Entity: Guest enforces invariants (non-empty fields, valid address).
        var guest = new Guest(
            fullName,
            emailNormalized,
            request.PhoneNumber.Trim(),
            address
        );

        // 5. Track entity in ApplicationDbContext.
        dbContext.Guests.Add(guest);

        // 6. Persist changes to PostgreSQL.
        // EntityBeforeSaveTrigger automatically handles CreatedAt and UpdatedAt UTC timestamps.
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Guest {GuestId} created.", guest.Id);

        // 7. Return Result.Created with the generated database ID.
        // Processors/GlobalResponseSender will map this to HTTP 201 Created on the server.
        return Result.Created(new GuestResponse.Create
        {
            GuestId = guest.Id
        });
    }

    /// <summary>
    /// a page of the guests that are not deleted, the ones staying now first, then the latest arrival, then by name
    /// the search term looks in the name, email and phone, case is ignored
    /// </summary>
    public async Task<Result<GuestResponse.Index>> GetIndexAsync(GuestRequest.Index request, CancellationToken ctx = default)
    {
        var today = EstateClock.Today();
        // an erased guest has nothing left to show
        var query = dbContext.Guests.AsNoTracking().Where(g => !g.IsDeleted && g.AnonymizedAt == null);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            // ? postgres compares strings with case, so both sides go to lower case
            var term = request.SearchTerm.Trim().ToLower();
            query = query.Where(g => g.Name.ToLower().Contains(term)
                || g.Email.ToLower().Contains(term)
                || g.Phone.Contains(term));
        }

        var totalCount = await query.CountAsync(ctx);

        // ! only the bookings that still have a room, a fully cancelled booking is no stay
        var rows = query.Select(g => new
        {
            g.Id,
            g.Name,
            g.Email,
            g.Phone,
            g.CanPayOnSite,
            Bookings = g.Bookings.Where(b => !b.IsDeleted && b.Rooms.Any(r => !r.IsDeleted && r.CancelledAt == null)),
        });

        var guests = await rows
            .Select(g => new GuestDto.Index
            {
                Id = g.Id,
                Name = g.Name,
                Email = g.Email,
                Phone = g.Phone,
                StayCount = g.Bookings.Count(b => b.CheckOut <= today),
                LastCheckIn = g.Bookings.Max(b => (DateOnly?)b.CheckIn),
                LastCheckOut = g.Bookings.OrderByDescending(b => b.CheckIn).Select(b => (DateOnly?)b.CheckOut).FirstOrDefault(),
                IsStaying = g.Bookings.Any(b => b.CheckIn <= today && b.CheckOut > today),
                CanPayOnSite = g.CanPayOnSite,
            })
            .OrderByDescending(g => g.IsStaying)
            // ! postgres puts null first when sorting descending, the guests without a stay go last
            .ThenByDescending(g => g.LastCheckIn.HasValue)
            .ThenByDescending(g => g.LastCheckIn)
            .ThenBy(g => g.Name)
            .Skip(request.Skip)
            .Take(request.Take)
            .ToListAsync(ctx);

        return Result.Success(new GuestResponse.Index
        {
            Guests = guests,
            TotalCount = totalCount,
        });
    }

    /// <inheritdoc />
    public async Task<Result> SetOnSitePaymentAsync(GuestRequest.SetOnSitePayment request, CancellationToken ctx = default)
    {
        var guest = await dbContext.Guests
            .SingleOrDefaultAsync(g => g.Id == request.GuestId && !g.IsDeleted && g.AnonymizedAt == null, ctx);
        if (guest is null)
            return Result.NotFound("This guest was not found.");

        guest.CanPayOnSite = request.CanPayOnSite;
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("On site payment of guest {GuestId} set to {CanPayOnSite}.", guest.Id, guest.CanPayOnSite);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<GuestResponse.OnSitePaymentEligibility>> GetOnSitePaymentEligibilityAsync(
        GuestRequest.OnSitePaymentEligibility request, CancellationToken ctx = default)
        => Result.Success(new GuestResponse.OnSitePaymentEligibility
        {
            IsEligible = await IsOnSitePaymentEligibleAsync(dbContext, request.Email, ctx),
        });

    /// <summary>
    /// same exact email match as the booking uses to find the guest, so the booking lands on the guest that was checked
    /// </summary>
    public static Task<bool> IsOnSitePaymentEligibleAsync(ApplicationDbContext dbContext, string email, CancellationToken ctx)
    {
        // ! normalized like the stored email, Jan@Example.com must find the guest saved as jan@example.com
        var normalized = Guest.NormalizeEmail(email);
        return dbContext.Guests.AnyAsync(g => g.Email == normalized && g.CanPayOnSite && !g.IsDeleted && g.AnonymizedAt == null, ctx);
    }

    /// <inheritdoc />
    public async Task<Result> DeletePersonalDataAsync(int guestId, CancellationToken ctx = default)
    {
        var guest = await dbContext.Guests
            .Include(g => g.Bookings)
                .ThenInclude(b => b.Rooms)
            // ! the payments too, a cancelled booking with a deposit must keep the guest on its bill
            .Include(g => g.Bookings)
                .ThenInclude(b => b.Payments)
            .AsSplitQuery()
            .SingleOrDefaultAsync(g => g.Id == guestId && !g.IsDeleted && g.AnonymizedAt == null, ctx);

        if (guest is null)
            return Result.NotFound("This guest was not found or is already erased.");

        // ! erasing a guest who is here or still coming leaves a booking nobody can contact
        // the day at the estate, the same day the guest list uses to show a stay now or later
        var today = EstateClock.Today();
        var hasStayToCome = guest.Bookings.Any(b => !b.IsDeleted
            && b.CheckOut > today
            && b.Rooms.Any(r => !r.IsDeleted && r.CancelledAt == null));
        if (hasStayToCome)
            return Result.Conflict("This guest has a stay now or later, cancel it before erasing the guest.");

        // a code kept for this guest gets the erased email, so it can't be used by anyone, instead of becoming public
        // ? postgres compares with case, both sides go to lower case
        var email = guest.Email.ToLower();
        var promotionCodes = await dbContext.PromotionCodes
            .Where(p => p.EmailRestriction != null && p.EmailRestriction.ToLower() == email)
            .ToListAsync(ctx);
        foreach (var code in promotionCodes)
            code.EmailRestriction = Guest.AnonymizedEmail(guest.Id);

        // the remarks are typed by the guest when booking, often health data like an allergy (GDPR art. 9),
        // a bill does not need them
        foreach (var booking in guest.Bookings)
        {
            booking.SetRemarks(null);

            // a bill still open or a payment of a cancelled booking must keep the guest 10 years, like a settled bill,
            // a settled bill already has its copy, the one of the bill that was issued
            var keepForBilling = booking.IsSettled || (!booking.IsDeleted && booking.NeedsGuestForBilling);
            if (keepForBilling && !booking.IsSettled)
                booking.KeepGuestForBilling(); // ! only fills an empty copy, what was typed for the booking stays

            // what was typed for the booking is personal data too: the phone always goes (it is not on a bill),
            // the name and address only stay where the bill must be kept (art. 17(3)(b))
            booking.ForgetBooker(keepForBilling);
        }

        guest.Anonymize(DateTime.UtcNow);

        // the reviews of the stays carry the name the guest chose and their own words, they go for good
        // ! ExecuteDelete skips the soft delete trigger, so no row keeps the text, it runs in the same transaction as the erasure
        var reviewCount = 0;
        if (dbContext.Database.IsRelational())
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(ctx);
            reviewCount = await dbContext.Reviews
                .Where(r => r.BookingId != null && r.Booking!.Guest.Id == guestId)
                .ExecuteDeleteAsync(ctx);
            await dbContext.SaveChangesAsync(ctx);
            await transaction.CommitAsync(ctx);
        }
        else
        {
            // * the in memory provider of the unit tests has no transactions and no ExecuteDelete, the postgres tests cover the reviews
            await dbContext.SaveChangesAsync(ctx);
        }

        // the id only, the log must not keep what was just erased
        Log.Information("Personal data of guest {GuestId} erased, {PromotionCodeCount} promotion code(s) closed, {ReviewCount} review(s) deleted.",
            guest.Id, promotionCodes.Count, reviewCount);
        return Result.Success();
    }
}
