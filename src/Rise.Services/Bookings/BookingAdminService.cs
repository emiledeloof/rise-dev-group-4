using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Bookings;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.Common;
using Rise.Services.Pricing;
using Rise.Shared.Bookings;
using Rise.Shared.Common;
using Rise.Shared.Email;

namespace Rise.Services.Bookings;

/// <summary>
/// Handles admin-only booking operations (detail, summary, overview list, matrix calendar, cancellations, and refunds).
/// </summary>
public sealed class BookingAdminService(
    ApplicationDbContext dbContext,
    IEmailService emailService) : IBookingAdminService
{
    private static readonly TimeSpan EmailTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Returns everything about one booking for the admin detail page, including private guest data.
    /// </summary>
    public async Task<Result<BookingDto.AdminDetail>> GetDetailAsync(int bookingId, CancellationToken ctx = default)
    {
        var booking = await dbContext.Bookings
            .AsNoTracking()
            .AsSplitQuery()
            .Include(x => x.Guest)
            .Include(x => x.Rooms)
                .ThenInclude(x => x.Room)
                    .ThenInclude(x => x.RoomType)
            .Include(x => x.Payments)
            .Include(x => x.BillLines)
            .SingleOrDefaultAsync(x => x.Id == bookingId && !x.IsDeleted, ctx);

        if (booking is null)
        {
            return Result.NotFound($"Booking with ID '{bookingId}' was not found.");
        }

        return Result.Success(ToAdminDetailDto(booking));
    }

    /// <summary>
    /// Loads only what the booking popup of the matrix shows, a projection so the refund rules, payments and address stay in the db.
    /// A deleted booking is treated as not found.
    /// </summary>
    public async Task<Result<BookingDto.Summary>> GetSummaryAsync(int bookingId, CancellationToken ctx = default)
    {
        var row = await dbContext.Bookings
            .AsNoTracking()
            .Where(x => x.Id == bookingId && !x.IsDeleted)
            .Select(b => new
            {
                b.BookingNumber,
                b.CheckIn,
                b.CheckOut,
                // who booked this one, same rule as Booking.ContactName, written out so EF can translate it
                GuestName = b.Guest.AnonymizedAt == null && b.BilledName != null ? b.BilledName : b.Guest.Name,
                GuestEmail = b.Guest.Email,
                GuestPhone = b.Guest.AnonymizedAt == null && b.ContactPhone != null ? b.ContactPhone : b.Guest.Phone,
                Rooms = b.Rooms
                    .Where(r => !r.IsDeleted)
                    .OrderBy(r => r.Room.RoomNumber)
                    .Select(r => new { r.Room.RoomNumber, IsCancelled = r.CancelledAt != null })
                    .ToList(),
                IsBillSettled = b.SettledAt != null,
                HasSettledPayment = b.Payments.AsQueryable().Any(BookingStatusRule.IsSettled),
            })
            .SingleOrDefaultAsync(ctx);

        if (row is null)
        {
            return Result.NotFound($"Booking with ID '{bookingId}' was not found.");
        }

        // same rule as Booking.IsCancelled, all rooms that are not deleted are cancelled
        var isCancelled = row.Rooms.Count > 0 && row.Rooms.All(r => r.IsCancelled);
        return Result.Success(new BookingDto.Summary
        {
            BookingNumber = row.BookingNumber,
            Status = BookingStatusRule.For(isCancelled, row.IsBillSettled, row.HasSettledPayment),
            CheckIn = row.CheckIn,
            CheckOut = row.CheckOut,
            Nights = row.CheckOut.DayNumber - row.CheckIn.DayNumber,
            GuestName = row.GuestName,
            GuestEmail = row.GuestEmail,
            GuestPhone = row.GuestPhone,
            RoomNumbers = row.Rooms.Select(r => r.RoomNumber).ToList(),
        });
    }

    private static BookingDto.AdminDetail ToAdminDetailDto(Booking booking)
    {
        var nights = booking.CheckOut.DayNumber - booking.CheckIn.DayNumber;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var rooms = booking.Rooms
            .Where(x => !x.IsDeleted)
            .Select(x =>
            {
                var isRefundable = x.CancellationPolicy is CancellationPolicy.Refundable;
                // a cancelled room shows the refund of the day it was cancelled, an active one the refund of today
                var referenceDate = x.CancelledAt is { } cancelled ? EstateClock.DateOf(cancelled) : today;
                return new BookingDto.AdminRoomDto
                {
                    BookingRoomId = x.Id,
                    RoomId = x.Room.Id,
                    RoomNumber = x.Room.RoomNumber,
                    RoomName = x.Room.RoomType.Name,
                    MaxGuests = x.Room.RoomType.MaxGuests,
                    RateName = x.RateName,
                    PricePerNight = x.PricePerNight,
                    Total = PriceCalculator.Total(x.PricePerNight, nights),
                    DiscountAmount = x.DiscountAmount,
                    IsRefundable = isRefundable,
                    FullRefundDays = x.FullRefundDays,
                    PartialRefundDays = x.PartialRefundDays,
                    PartialRefundPercent = x.PartialRefundPercent,
                    FullRefundUntil = isRefundable ? booking.CheckIn.AddDays(-x.FullRefundDays) : null,
                    PartialRefundUntil = isRefundable ? booking.CheckIn.AddDays(-x.PartialRefundDays) : null,
                    RefundReferenceDate = referenceDate,
                    RefundPercent = RefundCalculator.RefundPercent(x, booking.CheckIn, referenceDate),
                    RefundAmount = RefundCalculator.RefundAmount(x, booking.CheckIn, nights, referenceDate),
                    Cancellation = x.CancelledAt is { } cancelledAt
                        ? new BookingDto.AdminRoomCancellationDto
                        {
                            CancelledAt = cancelledAt,
                            Reason = x.CancellationReason!,
                            RefundAmount = x.RefundAmount,
                            RefundPaidOn = x.RefundPaidOn,
                            RefundPaidAmount = x.RefundPaidAmount,
                            RefundNote = x.RefundNote,
                        }
                        : null,
                };
            })
            .OrderBy(x => x.RoomNumber)
            .ToList();
        var payments = booking.Payments.Where(x => !x.IsDeleted).ToList();
        var paidAmount = booking.PaidAmount;
        var refundedAmount = booking.RefundedAmount;

        return new BookingDto.AdminDetail
        {
            Id = booking.Id,
            BookingNumber = booking.BookingNumber,
            CreatedAt = booking.CreatedAt,
            Source = booking.Source,
            PaymentOption = booking.PaymentOption.ToString(),
            Status = BookingStatusRule.For(booking),
            RefundStatus = BookingStatusRule.RefundStatusFor(booking),
            CheckIn = booking.CheckIn,
            CheckOut = booking.CheckOut,
            Nights = nights,
            Adults = booking.Adults,
            Language = booking.Language,
            TotalAmount = rooms.Sum(x => x.Total),
            ActiveAmount = rooms.Where(x => x.Cancellation is null).Sum(x => x.Total),
            OtherServicesAmount = booking.BillLines.Where(x => !x.IsDeleted).Sum(x => x.Total),
            PaidAmount = paidAmount,
            RefundedAmount = refundedAmount,
            RefundPaidAmount = booking.RefundPaidTotal,
            RefundOpenAmount = booking.RefundOpenAmount,
            RefundableAmount = Math.Max(paidAmount - refundedAmount, 0m),
            Guest = new BookingDto.AdminGuestDto
            {
                Id = booking.Guest.Id,
                // who booked this one, as typed for it, the guest itself is never changed by the anonymous form
                Name = booking.ContactName,
                Email = booking.Guest.Email,
                Phone = booking.ContactPhoneOrGuest,
                AddressLine1 = booking.ContactAddress.AddressLine1,
                AddressLine2 = booking.ContactAddress.AddressLine2,
                Country = booking.ContactAddress.Country,
            },
            Rooms = rooms,
            Payments = payments
                .OrderBy(x => x.Id)
                .Select(x => new BookingDto.AdminPaymentDto
                {
                    Id = x.Id,
                    Amount = x.Amount,
                    PaidAt = x.PaidAt,
                    InvoiceNumber = x.InvoiceNumber,
                    CardBrand = x.CardBrand,
                    CardLast4 = x.CardLast4,
                    StripeReceiptUrl = x.StripeReceiptUrl,
                    Method = x.Method.ToString(),
                    Reference = x.Reference,
                })
                .ToList(),
            Remarks = booking.Remarks,
            PromotionCode = booking.AppliedPromotionCode,
            PromotionDiscount = booking.PromotionDiscount,
        };
    }

    private static string Euro(decimal amount) => $"€{amount.ToString("0.00", CultureInfo.InvariantCulture)}";

    /// <summary>
    /// Cancels the selected rooms and records the refund of each, selecting all rooms cancels the whole booking.
    /// ! no refund is executed here, the admin pays it back by hand in Stripe
    /// </summary>
    public async Task<Result<BookingResponse.Cancel>> CancelAsync(BookingRequest.Cancel request, CancellationToken ctx = default)
    {
        var booking = await dbContext.Bookings
            .AsSplitQuery()
            .Include(x => x.Rooms)
                .ThenInclude(x => x.Room)
                    .ThenInclude(x => x.RoomType)
            .Include(x => x.Payments)
            .Include(x => x.Guest)
            .SingleOrDefaultAsync(x => x.Id == request.BookingId && !x.IsDeleted, ctx);

        if (booking is null)
        {
            return Result.NotFound($"Booking with ID '{request.BookingId}' was not found.");
        }

        if (booking.IsCancelled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is already cancelled.");
        }

        if (booking.IsSettled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is settled, it can't be cancelled.");
        }

        // ! the validator checks the request, these checks repeat the rules of Booking.CancelRooms that need the loaded booking,
        // so the admin gets a Result with a clear msg, the domain checks everything again and throws, it stays the backstop
        // change a rule in both places, the rules shared with the guest are in SaveCancellationAsync
        var cancellations = new List<RoomCancellation>();
        foreach (var selection in request.Rooms)
        {
            var bookingRoom = BookingCancellationHelper.FindRoom(booking, selection.BookingRoomId);
            if (bookingRoom is null)
            {
                return Result.NotFound($"Booking {booking.BookingNumber} has no room with ID '{selection.BookingRoomId}'.");
            }

            if (bookingRoom.IsCancelled)
            {
                return Result.Conflict($"Room {bookingRoom.Room.RoomNumber} is already cancelled.");
            }

            if (selection.RefundAmount > bookingRoom.DiscountedTotal)
            {
                return Result.Invalid(new ValidationError(
                    $"The refund of room {bookingRoom.Room.RoomNumber} can't be more than its price ({Euro(bookingRoom.DiscountedTotal)})."));
            }

            cancellations.Add(new RoomCancellation(bookingRoom, selection.RefundAmount));
        }

        var refundable = booking.PaidAmount - booking.RefundedAmount;
        var refundAmount = cancellations.Sum(x => x.RefundAmount ?? 0m);
        if (refundAmount > refundable)
        {
            return Result.Invalid(new ValidationError(
                $"The refunds can't be more than what can still be refunded ({Euro(Math.Max(refundable, 0m))})."));
        }

        var cancelledAt = DateTime.UtcNow;
        var saved = await BookingCancellationHelper.SaveCancellationAsync(
            dbContext, booking, cancellations, cancelledAt, request.Reason, request.Adults, ctx);
        if (!saved.IsSuccess)
        {
            return saved;
        }

        var remainingRoomCount = booking.ActiveRooms.Count;
        var guestNotified = request.NotifyGuest
            && await TrySendRefundDecisionAsync(booking, cancellations, cancelledAt, request.Reason, remainingRoomCount);

        return Result.Success(new BookingResponse.Cancel
        {
            BookingId = booking.Id,
            BookingNumber = booking.BookingNumber,
            CancelledAt = cancelledAt,
            RefundAmount = refundAmount,
            CancelledRoomCount = cancellations.Count,
            RemainingRoomCount = remainingRoomCount,
            GuestNotified = guestNotified,
        });
    }

    /// <summary>
    /// Emails the refund decision of cancelled rooms to the guest.
    /// ! the decision is already saved, a failing email is only logged so the admin is told but the decision stays
    /// </summary>
    /// <returns>true when the email was sent</returns>
    private async Task<bool> TrySendRefundDecisionAsync(
        Booking booking, IReadOnlyCollection<RoomCancellation> cancellations, DateTime cancelledAt, string reason, int remainingRoomCount)
    {
        try
        {
            var email = new RefundDecisionEmail
            {
                GuestName = booking.ContactName,
                GuestEmail = booking.Guest.Email,
                BookingNumber = booking.BookingNumber,
                Language = booking.Language,
                CheckIn = booking.CheckIn,
                CheckOut = booking.CheckOut,
                CancelledAt = cancelledAt,
                Reason = reason.Trim(),
                RemainingRoomCount = remainingRoomCount,
                Rooms = cancellations
                    .Select(x => new RefundDecisionRoom
                    {
                        RoomNumber = x.Room.Room.RoomNumber,
                        RoomName = x.Room.Room.RoomType.Name,
                        IsRefundable = x.Room.CancellationPolicy is CancellationPolicy.Refundable,
                        RefundAmount = x.RefundAmount ?? 0m,
                    })
                    .ToList(),
            };

            // * not the request token, the cancellation is saved so the email should not stop when the admin leaves the page
            using var timeout = new CancellationTokenSource(EmailTimeout);
            await emailService.SendRefundDecisionAsync(email, timeout.Token);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex,
                "Failed to send the refund decision email for booking {BookingNumber}. The decision is saved.",
                booking.BookingNumber);
            return false;
        }
    }

    /// <summary>
    /// The admin decides the refund of a room the guest cancelled online, the policy only recommends an amount.
    /// ! no refund is executed here, the admin pays it back by hand and records it with <see cref="RecordRefundAsync"/>
    /// </summary>
    public async Task<Result<BookingResponse.Refund>> DecideRefundAsync(BookingRequest.DecideRefund request, CancellationToken ctx = default)
    {
        var booking = await LoadForRefundAsync(request.BookingId, ctx);
        if (booking is null)
        {
            return Result.NotFound($"Booking with ID '{request.BookingId}' was not found.");
        }

        var bookingRoom = BookingCancellationHelper.FindRoom(booking, request.BookingRoomId);
        if (bookingRoom is null)
        {
            return Result.NotFound($"Booking {booking.BookingNumber} has no room with ID '{request.BookingRoomId}'.");
        }

        // ! these checks repeat the rules of Booking.DecideRefund so the admin gets a clear msg, the domain stays the backstop
        // change a rule in both places
        if (!bookingRoom.IsCancelled)
        {
            return Result.Conflict($"Room {bookingRoom.Room.RoomNumber} is not cancelled, there is no refund to decide.");
        }

        if (!bookingRoom.NeedsRefundDecision)
        {
            return Result.Conflict($"The refund of room {bookingRoom.Room.RoomNumber} is already decided.");
        }

        if (request.RefundAmount > bookingRoom.DiscountedTotal)
        {
            return Result.Invalid(new ValidationError(
                $"The refund of room {bookingRoom.Room.RoomNumber} can't be more than its price ({Euro(bookingRoom.DiscountedTotal)})."));
        }

        var refundable = booking.PaidAmount - booking.RefundedAmount;
        if (request.RefundAmount > refundable)
        {
            return Result.Invalid(new ValidationError(
                $"The refunds can't be more than what can still be refunded ({Euro(Math.Max(refundable, 0m))})."));
        }

        booking.DecideRefund(bookingRoom, request.RefundAmount);

        var saved = await SaveRefundAsync(booking, bookingRoom, ctx);
        if (!saved.IsSuccess || !request.NotifyGuest)
        {
            return saved;
        }

        // only after the save, so nobody gets an email about a decision that failed
        var guestNotified = await TrySendRefundDecisionAsync(
            booking,
            [new RoomCancellation(bookingRoom, request.RefundAmount)],
            bookingRoom.CancelledAt!.Value,
            bookingRoom.CancellationReason!,
            booking.ActiveRooms.Count);

        return Result.Success(ToRefundResponse(booking, bookingRoom, guestNotified));
    }

    /// <summary>
    /// Records that the refund of a cancelled room was paid back by hand, so the booking no longer shows it as open.
    /// ! nothing is paid here, the admin already paid it in Stripe or by bank transfer
    /// </summary>
    public async Task<Result<BookingResponse.Refund>> RecordRefundAsync(BookingRequest.RecordRefund request, CancellationToken ctx = default)
    {
        var booking = await LoadForRefundAsync(request.BookingId, ctx);
        if (booking is null)
        {
            return Result.NotFound($"Booking with ID '{request.BookingId}' was not found.");
        }

        var bookingRoom = BookingCancellationHelper.FindRoom(booking, request.BookingRoomId);
        if (bookingRoom is null)
        {
            return Result.NotFound($"Booking {booking.BookingNumber} has no room with ID '{request.BookingRoomId}'.");
        }

        // ! these checks repeat the rules of Booking.RecordRefundPayment so the admin gets a clear msg, the domain stays the backstop
        // change a rule in both places
        if (!bookingRoom.IsCancelled)
        {
            return Result.Conflict($"Room {bookingRoom.Room.RoomNumber} is not cancelled, there is no refund to pay.");
        }

        if (!(bookingRoom.RefundAmount > 0))
        {
            return Result.Conflict($"No refund was decided for room {bookingRoom.Room.RoomNumber}.");
        }

        if (bookingRoom.IsRefundPaid)
        {
            return Result.Conflict($"The refund of room {bookingRoom.Room.RoomNumber} is already paid.");
        }

        // the validator allows 1 day of slack for the time zone of the browser
        if (request.PaidOn > DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1))
        {
            return Result.Invalid(new ValidationError("The payment date can't be in the future."));
        }

        if (request.Amount <= 0)
        {
            return Result.Invalid(new ValidationError("Please enter the amount that was paid back."));
        }

        if (request.Amount > bookingRoom.DiscountedTotal)
        {
            return Result.Invalid(new ValidationError(
                $"The refund of room {bookingRoom.Room.RoomNumber} can't be more than its price ({Euro(bookingRoom.DiscountedTotal)})."));
        }

        var refundable = booking.PaidAmount - (booking.RefundedAmount - bookingRoom.EffectiveRefund);
        if (request.Amount > refundable)
        {
            return Result.Invalid(new ValidationError(
                $"The refunds can't be more than what was paid, at most {Euro(Math.Max(refundable, 0m))} can be paid back for this room."));
        }

        booking.RecordRefundPayment(bookingRoom, request.PaidOn, request.Amount, request.Note);

        return await SaveRefundAsync(booking, bookingRoom, ctx);
    }

    /// <summary>
    /// Undoes a refund payment recorded by mistake, the refund of the room is open again.
    /// </summary>
    public async Task<Result<BookingResponse.Refund>> UndoRefundAsync(BookingRequest.UndoRefund request, CancellationToken ctx = default)
    {
        var booking = await LoadForRefundAsync(request.BookingId, ctx);
        if (booking is null)
        {
            return Result.NotFound($"Booking with ID '{request.BookingId}' was not found.");
        }

        var bookingRoom = BookingCancellationHelper.FindRoom(booking, request.BookingRoomId);
        if (bookingRoom is null)
        {
            return Result.NotFound($"Booking {booking.BookingNumber} has no room with ID '{request.BookingRoomId}'.");
        }

        if (!bookingRoom.IsRefundPaid)
        {
            return Result.Conflict($"The refund of room {bookingRoom.Room.RoomNumber} is not paid.");
        }

        // ! repeats the rule of Booking.UndoRefundPayment so the admin gets a clear msg, change it in both places
        // undoing puts the decided amount back, another room can have got the rest of the paid amount in the meantime
        var refundsAfterUndo = booking.RefundedAmount - bookingRoom.EffectiveRefund + (bookingRoom.RefundAmount ?? 0m);
        if (refundsAfterUndo > booking.PaidAmount)
        {
            return Result.Conflict(
                $"The refund of room {bookingRoom.Room.RoomNumber} can't be opened again: the refunds would total "
                + $"{Euro(refundsAfterUndo)}, more than the {Euro(booking.PaidAmount)} paid.");
        }

        booking.UndoRefundPayment(bookingRoom);

        return await SaveRefundAsync(booking, bookingRoom, ctx);
    }

    private Task<Booking?> LoadForRefundAsync(int bookingId, CancellationToken ctx)
        => dbContext.Bookings
            .AsSplitQuery()
            .Include(x => x.Rooms)
                .ThenInclude(x => x.Room)
                    .ThenInclude(x => x.RoomType)
            .Include(x => x.Payments)
            .Include(x => x.Guest)
            .SingleOrDefaultAsync(x => x.Id == bookingId && !x.IsDeleted, ctx);

    private async Task<Result<BookingResponse.Refund>> SaveRefundAsync(Booking booking, BookingRoom bookingRoom, CancellationToken ctx)
    {
        try
        {
            await dbContext.SaveChangesAsync(ctx);
        }
        catch (DbUpdateConcurrencyException)
        {
            // somebody else changed this refund between loading and saving, eg a double click
            return Result.Conflict($"The refund of room {bookingRoom.Room.RoomNumber} was changed in the meantime, please reload the booking.");
        }

        return Result.Success(ToRefundResponse(booking, bookingRoom, guestNotified: false));
    }

    private static BookingResponse.Refund ToRefundResponse(Booking booking, BookingRoom bookingRoom, bool guestNotified) => new()
    {
        BookingId = booking.Id,
        BookingRoomId = bookingRoom.Id,
        RefundStatus = BookingStatusRule.RefundStatusFor(booking),
        RefundOpenAmount = booking.RefundOpenAmount,
        GuestNotified = guestNotified,
    };

    /// <summary>
    /// Returns a paginated list of the bookings for the admin overview, optionally filtered on a status of <see cref="BookingStatusFilters"/>.
    /// Status is "Cancelled" when all rooms are cancelled, else "Paid" when at least one payment has been settled, otherwise "Pending".
    /// </summary>
    public async Task<Result<BookingResponse.Index>> GetIndexAsync(
        BookingRequest.Index request,
        CancellationToken ctx = default)
    {
        var query = dbContext.Bookings.Where(b => !b.IsDeleted);

        // before the count, so the total and the paging only cover the bookings of this guest
        if (request.GuestId is not null)
            query = query.Where(b => b.Guest.Id == request.GuestId);

        // same rules as Booking.IsCancelled and BookingStatusRule, a partly cancelled booking still has booked rooms so it counts as not cancelled
        var notCancelled = query.Where(b =>
            !b.Rooms.Any(r => !r.IsDeleted) || b.Rooms.Any(r => !r.IsDeleted && r.CancelledAt == null));
        query = request.Status switch
        {
            BookingStatusFilters.NotCancelled => notCancelled,
            BookingStatusFilters.Pending => notCancelled.Where(b => !b.Payments.AsQueryable().Any(BookingStatusRule.IsSettled)),
            BookingStatusFilters.Paid => notCancelled.Where(b => b.Payments.AsQueryable().Any(BookingStatusRule.IsSettled)),
            BookingStatusFilters.PartiallyCancelled => query.Where(b =>
                b.Rooms.Any(r => !r.IsDeleted && r.CancelledAt != null) && b.Rooms.Any(r => !r.IsDeleted && r.CancelledAt == null)),
            BookingStatusFilters.Cancelled => query.Where(b =>
                b.Rooms.Any(r => !r.IsDeleted) && !b.Rooms.Any(r => !r.IsDeleted && r.CancelledAt == null)),
            BookingStatusFilters.RefundToDecide => query.Where(b =>
                b.Rooms.Any(r => !r.IsDeleted && r.CancelledAt != null && r.RefundAmount == null)),
            // an open refund wins, like BookingStatusRule.RefundStatusFor
            BookingStatusFilters.RefundPending => query.Where(b =>
                b.Rooms.Any(r => !r.IsDeleted && r.CancelledAt != null && r.RefundAmount > 0 && r.RefundPaidOn == null)),
            BookingStatusFilters.Refunded => query.Where(b =>
                b.Rooms.Any(r => !r.IsDeleted && r.CancelledAt != null && r.RefundAmount > 0)
                && !b.Rooms.Any(r => !r.IsDeleted && r.CancelledAt != null
                    && (r.RefundAmount == null || (r.RefundAmount > 0 && r.RefundPaidOn == null)))),
            _ => query,
        };

        var totalCount = await query.CountAsync(ctx);

        query = request.OrderBy switch
        {
            "CheckIn" => request.OrderDescending
                ? query.OrderByDescending(b => b.CheckIn)
                : query.OrderBy(b => b.CheckIn),
            "CheckOut" => request.OrderDescending
                ? query.OrderByDescending(b => b.CheckOut)
                : query.OrderBy(b => b.CheckOut),
            "GuestName" => request.OrderDescending
                ? query.OrderByDescending(b => b.Guest.AnonymizedAt == null && b.BilledName != null ? b.BilledName : b.Guest.Name)
                : query.OrderBy(b => b.Guest.AnonymizedAt == null && b.BilledName != null ? b.BilledName : b.Guest.Name),
            _ => query.OrderByDescending(b => b.Id), // default: newest first
        };

        var rows = await query
            .AsNoTracking()
            .Skip(request.Skip)
            .Take(request.Take)
            .Select(b => new
            {
                b.Id,
                b.BookingNumber,
                b.CheckIn,
                b.CheckOut,
                GuestName = b.Guest.AnonymizedAt == null && b.BilledName != null ? b.BilledName : b.Guest.Name,
                Rooms = b.Rooms
                    .Where(r => !r.IsDeleted)
                    .Select(r => new
                    {
                        r.PricePerNight,
                        r.Room.RoomNumber,
                        IsCancelled = r.CancelledAt != null,
                        NeedsRefundDecision = r.CancelledAt != null && r.RefundAmount == null,
                        HasRefund = r.CancelledAt != null && r.RefundAmount > 0,
                        IsRefundPaid = r.RefundPaidOn != null,
                    })
                    .ToList(),
                IsBillSettled = b.SettledAt != null,
                HasSettledPayment = b.Payments.AsQueryable().Any(BookingStatusRule.IsSettled),
            })
            .ToListAsync(ctx);

        // PriceCalculator can't be translated to SQL, so the total is calculated after loading
        var bookings = rows.Select(x =>
        {
            var nights = x.CheckOut.DayNumber - x.CheckIn.DayNumber;
            var cancelledRoomCount = x.Rooms.Count(r => r.IsCancelled);
            var isCancelled = x.Rooms.Count > 0 && cancelledRoomCount == x.Rooms.Count;
            // a fully cancelled booking keeps showing what was booked, otherwise only what is still booked counts
            var shownRooms = isCancelled ? x.Rooms : x.Rooms.Where(r => !r.IsCancelled).ToList();
            return new BookingDto.Index
            {
                Id = x.Id,
                BookingNumber = x.BookingNumber,
                CheckIn = x.CheckIn,
                CheckOut = x.CheckOut,
                GuestName = x.GuestName,
                TotalAmount = shownRooms.Sum(r => PriceCalculator.Total(r.PricePerNight, nights)),
                RoomNumbers = shownRooms.Select(r => r.RoomNumber).ToList(),
                Status = BookingStatusRule.For(isCancelled, x.IsBillSettled, x.HasSettledPayment),
                RoomCount = x.Rooms.Count,
                CancelledRoomCount = cancelledRoomCount,
                RefundStatus = BookingStatusRule.RefundStatusFor(
                    cancelledRoomCount,
                    x.Rooms.Count(r => r.NeedsRefundDecision),
                    x.Rooms.Count(r => r.HasRefund),
                    x.Rooms.Count(r => r.HasRefund && !r.IsRefundPaid)),
            };
        }).ToList();

        return Result.Success(new BookingResponse.Index
        {
            Bookings = bookings,
            TotalCount = totalCount,
        });
    }

    /// <summary>
    /// Returns all rooms with the bookings that overlap the requested date window,
    /// used to render the admin booking matrix calendar.
    /// </summary>
    public async Task<Result<BookingResponse.Matrix>> GetMatrixAsync(
        BookingRequest.Matrix request,
        CancellationToken ctx = default)
    {
        var windowEnd = request.WindowStart.AddDays(request.WindowDays);

        // Load all non-deleted rooms ordered by name
        // * the name is the one of the type, the number keeps two rooms of a type in a fixed order
        var rooms = await dbContext.Rooms
            .AsNoTracking()
            .Where(r => !r.IsDeleted)
            .OrderBy(r => r.RoomType.Name)
            .ThenBy(r => r.RoomNumber)
            .Select(r => new { r.Id, r.RoomNumber, r.RoomType.Name })
            .ToListAsync(ctx);

        // Load all non-deleted booking-room entries that overlap the window in one query,
        // navigating from the owning side (BookingRoom → Booking, Booking → Guest/Payments).
        // Both paid (Occupied) and unpaid (Temporary) bookings are included so the matrix
        // can colour-code them differently. Cancelled rooms are excluded.
        var overlapping = await dbContext.BookingRooms
            .AsNoTracking()
            .Overlapping(request.WindowStart, windowEnd)
            .Select(br => new
            {
                RoomId = br.Room.Id,
                br.Booking.Id,
                br.Booking.BookingNumber,
                GuestName = br.Booking.Guest.AnonymizedAt == null && br.Booking.BilledName != null ? br.Booking.BilledName : br.Booking.Guest.Name,
                br.Booking.CheckIn,
                br.Booking.CheckOut,
                br.Booking.Adults,
                IsPaid = br.Booking.Payments.Any(p => p.PaidAt != null),
                IsBillSettled = br.Booking.SettledAt != null,
            })
            .ToListAsync(ctx);

        // Group bookings by room and build the response
        var bookingsByRoom = overlapping
            .GroupBy(br => br.RoomId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var closures = await dbContext.RoomClosures
            .AsNoTracking()
            .Where(d => !d.IsDeleted && d.IsActive
                     && d.From < windowEnd && d.To >= request.WindowStart)
            .Select(d => new { RoomId = d.Room.Id, d.Id, d.From, d.To, d.Reason })
            .ToListAsync(ctx);

        var closuresByRoom = closures
            .GroupBy(d => d.RoomId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var rows = rooms.Select(r =>
        {
            var roomBookings = bookingsByRoom.TryGetValue(r.Id, out var brs) ? brs : [];
            var roomClosures = closuresByRoom.TryGetValue(r.Id, out var ds) ? ds : [];
            return new BookingDto.MatrixRow
            {
                RoomId = r.Id,
                RoomNumber = r.RoomNumber,
                RoomName = r.Name,
                Bookings = roomBookings.Select(b => new BookingDto.MatrixBooking
                {
                    Id = b.Id,
                    BookingNumber = b.BookingNumber,
                    GuestName = b.GuestName,
                    CheckIn = b.CheckIn,
                    CheckOut = b.CheckOut,
                    Adults = b.Adults,
                    Status = b.IsBillSettled ? CellStatus.Settled
                        : b.IsPaid ? CellStatus.Occupied
                        : CellStatus.Temporary,
                }).ToList(),
                Closures = roomClosures.Select(d => new BookingDto.MatrixClosure
                {
                    Id = d.Id,
                    From = d.From,
                    To = d.To,
                    Reason = d.Reason,
                }).ToList(),
            };
        }).ToList();

        return Result.Success(new BookingResponse.Matrix
        {
            WindowStart = request.WindowStart,
            WindowDays = request.WindowDays,
            Rows = rows,
        });
    }
}
