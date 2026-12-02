using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Bookings;
using Rise.Domain.ExtraServices;
using Rise.Domain.Guests;
using Rise.Domain.Promotions;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.Common;
using Rise.Services.Email;
using Rise.Services.Identity;
using Rise.Services.Payments;
using Rise.Services.Pricing;
using Rise.Services.Guests;
using Rise.Shared.Bookings;
using Rise.Shared.Common;
using Rise.Shared.Email;
using Rise.Shared.Guests;
using Rise.Shared.Identity;
using Rise.Shared.PromotionCodes;
using ExtraServicePricing = Rise.Shared.ExtraServices.ExtraServicePricing;
using SharedCadence = Rise.Shared.ExtraServices.ChargeCadence;
using System.Security.Cryptography.X509Certificates;

namespace Rise.Services.Bookings;

/// <summary>
/// Handles booking payment operations.
/// </summary>
public sealed class BookingService(
    ApplicationDbContext dbContext,
    IStripePaymentGateway stripePaymentGateway,
    IConfiguration configuration,
    ILanguageProvider languageProvider,
    IEmailService emailService,
    ISessionContextProvider? sessionContextProvider = null,
    BookingCancellationMailer? cancellationMailer = null) : IBookingService
{
    private static readonly TimeSpan EmailTimeout = TimeSpan.FromSeconds(10);

    public async Task<Result<BookingResponse.CheckoutSession>> CreateCheckoutSessionAsync(
        BookingRequest.CreateCheckoutSession request,
        CancellationToken cancellationToken = default)
    {
        var booking = await dbContext.Bookings
            .AsSplitQuery()
            .Include(x => x.Guest)
            .Include(x => x.Rooms)
            .ThenInclude(x => x.Rate)
            .Include(x => x.Payments)
            .Include(x => x.BillLines)
            .SingleOrDefaultAsync(x => x.Id == request.BookingId, cancellationToken);

        if (booking is null)
            return Result.NotFound($"Booking with Id '{request.BookingId}' was not found.");

        if (booking.Rooms.Count == 0)
            return Result.Invalid(new ValidationError("The booking has no rooms."));

        if (booking.IsCancelled)
            return Result.Conflict("The booking has been cancelled.");

        // cancelled rooms are not charged, the extras booked with the rooms are
        if (booking.AmountDue <= 0)
            return Result.Invalid(new ValidationError("The booking amount must be greater than zero."));

        var amount = Math.Max(0m, booking.AmountDue - booking.PaidAmount);

        if (amount <= 0)
            return Result.Conflict("The booking has already been paid.");

        var payment = booking.Payments
            .SingleOrDefault(x => !x.IsPaid && string.IsNullOrWhiteSpace(x.StripeCheckoutSession));

        if (payment is null)
            payment = booking.AddPayment(amount);
        else
            // ! a room can be cancelled since this payment was made, Stripe charges the new amount so the payment must match
            payment.ChangeAmount(amount);

        if (payment.Id == 0)
            await dbContext.SaveChangesAsync(cancellationToken);

        var cancelUrl = configuration["Stripe:CancelUrl"]
            ?? throw new InvalidOperationException("Stripe:CancelUrl is not configured.");
        if (!cancelUrl.Contains("{CHECKOUT_SESSION_ID}"))
        {
            var separator = cancelUrl.Contains('?') ? "&" : "?";
            cancelUrl = $"{cancelUrl}{separator}session_id={{CHECKOUT_SESSION_ID}}";
        }

        var stripeSession = await stripePaymentGateway.CreateCheckoutSessionAsync(
            new StripeCheckoutSessionRequest(
                booking.Id.ToString(),
                payment.Id.ToString(),
                booking.BookingNumber,
                amount,
                configuration["Stripe:Currency"] ?? "eur",
                configuration["Stripe:SuccessUrl"]
                    ?? throw new InvalidOperationException("Stripe:SuccessUrl is not configured."),
                cancelUrl,
                booking.Guest.Email,
                // the checkout page is shown in the language the guest booked in
                booking.Language),
            cancellationToken);

        payment.SetStripeCheckoutSession(stripeSession.SessionId, stripeSession.CheckoutUrl);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(new BookingResponse.CheckoutSession
        {
            CheckoutUrl = stripeSession.CheckoutUrl,
            SessionId = stripeSession.SessionId
        });
    }

    /// <summary>
    /// Saves the booking when the guest clicks "Pay now": checks the rooms and rates, checks availability,
    /// creates or updates the guest and stores everything in one SaveChanges.
    /// </summary>
    public async Task<Result<BookingResponse.Create>> CreateAsync(BookingRequest.Create request, CancellationToken ctx = default)
    {
        var isAdmin = sessionContextProvider?.User?.IsInRole(AppRoles.Administrator) == true;

        // a guest may pick Stripe, or pay on site when the admin allowed their email, the rest is for manual bookings
        var isPayOnSite = string.Equals(request.PaymentOption, BookingPaymentOptions.PayOnSite, StringComparison.Ordinal);
        var isManualBookingRequest = !string.IsNullOrWhiteSpace(request.Source)
            || !(isPayOnSite || string.Equals(request.PaymentOption, BookingPaymentOptions.Stripe, StringComparison.Ordinal));
        if (isManualBookingRequest && !isAdmin)
        {
            return Result.Forbidden("Only administrators can create manual bookings.");
        }

        if (isPayOnSite && !isAdmin && !await GuestService.IsOnSitePaymentEligibleAsync(dbContext, request.Guest.Email, ctx))
        {
            return Result.Forbidden("Paying on site is not available for this e-mail address.");
        }

        var hasPriceOverride = request.Rooms.Any(x => x.CustomNetPricePerNight.HasValue);
        if (hasPriceOverride && !isAdmin)
        {
            return Result.Forbidden("Only administrators can override the calculated price.");
        }

        if (request.Rooms.Any(x => x.CustomNetPricePerNight is <= 0m))
        {
            return Result.Invalid(new ValidationError("The custom net price must be greater than zero."));
        }

        if (!Enum.TryParse<BookingPaymentOption>(request.PaymentOption, ignoreCase: false, out var paymentOption)
            || !Enum.IsDefined(paymentOption))
        {
            return Result.Invalid(new ValidationError("Please choose a valid payment option."));
        }

        var roomIds = request.Rooms.Select(x => x.RoomId).ToList();

        var rooms = await dbContext.Rooms
            .Include(x => x.RoomType)
                .ThenInclude(x => x.Rates)
                    .ThenInclude(x => x.IncludedServices)
            // ! the booked room copies the refund rules of the policy
            .Include(x => x.RoomType)
                .ThenInclude(x => x.Rates)
                    .ThenInclude(x => x.RefundPolicy)
            .Where(x => !x.IsDeleted && roomIds.Contains(x.Id))
            .ToListAsync(ctx);

        if (rooms.Count != roomIds.Count)
        {
            return Result.NotFound("One or more selected rooms were not found.");
        }

        // ! the admin can close a type while the guest is still on the booking page
        var closedRoom = rooms.FirstOrDefault(x => !x.RoomType.IsActive);
        if (closedRoom is not null)
        {
            return Result.Conflict($"'{closedRoom.RoomType.Name}' is no longer available for booking.");
        }

        // pair every room with the rate the guest chose, the rate must belong to the type of that room
        var selections = new List<(Room Room, Rate Rate, decimal? CustomNetPricePerNight)>();
        foreach (var selection in request.Rooms)
        {
            var room = rooms.Single(x => x.Id == selection.RoomId);
            var rate = room.RoomType.Rates.SingleOrDefault(x => x.Id == selection.RateId && !x.IsDeleted && x.IsActive);
            if (rate is null)
            {
                return Result.Invalid(new ValidationError(
                    $"The selected rate is not available for room '{room.RoomType.Name}'."));
            }

            // server side check of the min nb of nights, the search already hides these rates but it can be bypassed
            if (request.CheckOut.DayNumber - request.CheckIn.DayNumber < rate.MinNights)
            {
                return Result.Invalid(new ValidationError(
                    $"Room '{room.RoomType.Name}' needs at least {rate.MinNights} nights."));
            }

            var lastNight = request.CheckOut.AddDays(-1);
            if ((rate.StartDate is not null && rate.StartDate > request.CheckIn)
                || (rate.EndDate is not null && rate.EndDate < lastNight))
            {
                return Result.Invalid(new ValidationError(
                    $"The selected rate is not available for room '{room.RoomType.Name}' on these dates."));
            }

            selections.Add((room, rate, selection.CustomNetPricePerNight));
        }

        // server side check of the nb of guests, the search already hides rooms that are too small but it can be bypassed
        var capacity = selections.Sum(x => x.Room.RoomType.MaxGuests);
        if (request.Adults > capacity)
        {
            return Result.Invalid(new ValidationError(
                $"The selected rooms fit at most {capacity} guests."));
        }

        var nights = request.CheckOut.DayNumber - request.CheckIn.DayNumber;
        var extras = await LoadExtrasAsync(request, selections.Select(x => x.Rate).ToList(), nights, ctx);
        if (!extras.IsSuccess)
            return Result.Invalid(extras.ValidationErrors);

        // TODO: two simultaneous requests can both pass this check, add a Postgres exclusion constraint
        // or a serializable transaction (InMemory tests don't support transactions)
        var takenRoomIds = await dbContext.BookingRooms
            .Overlapping(request.CheckIn, request.CheckOut)
            .Where(br => roomIds.Contains(br.Room.Id))
            .Select(br => br.Room.Id)
            .Distinct()
            .ToListAsync(ctx);

        if (takenRoomIds.Count > 0)
        {
            var takenNames = rooms.Where(x => takenRoomIds.Contains(x.Id)).Select(x => x.RoomType.Name);
            return Result.Conflict(
                $"{string.Join(", ", takenNames)} is no longer available for these dates.");
        }

        var closedRoomIds = await dbContext.RoomClosures
            .Where(d => !d.IsDeleted && d.IsActive
                     && roomIds.Contains(d.Room.Id)
                     && d.From < request.CheckOut && d.To >= request.CheckIn)
            .Select(d => d.Room.Id)
            .Distinct()
            .ToListAsync(ctx);

        if (closedRoomIds.Count > 0)
        {
            var closedNames = rooms
                .Where(x => closedRoomIds.Contains(x.Id))
                .Select(x => x.RoomType.Name);
            return Result.Conflict(
                $"{string.Join(", ", closedNames)} is not available for these dates.");
        }

        var guest = await UpsertGuestAsync(request.Guest, ctx);
        var settings = await dbContext.GeneralSettings
            .AsNoTracking()
            .SingleAsync(item => item.Id == GeneralSettings.SingletonId, ctx);

        var bookingNumber = await GenerateBookingNumberAsync(ctx);
        // the site language of the guest, from the Accept-Language header the client sends
        var booking = new Booking(bookingNumber, guest, request.CheckIn, request.CheckOut, request.Adults, languageProvider.Language, request.Source, paymentOption);
        booking.SetRemarks(request.Remarks);

        var netPricePerNightByRoomId = new Dictionary<int, decimal>(selections.Count);
        foreach (var (room, rate, customNetPricePerNight) in selections)
        {
            var netPricePerNight = customNetPricePerNight.HasValue
                ? PriceCalculator.RoundToCents(customNetPricePerNight.Value)
                : rate.PricePerNight;
            netPricePerNightByRoomId[room.Id] = netPricePerNight;
            var pricePerNight = PriceCalculator.InclusiveOfVat(
                netPricePerNight,
                settings.IsVatEnabled,
                settings.VatPercentage);
            // the VAT pct is kept on the room, so the bill still shows the right VAT after the setting changes
            booking.AddRoom(room, rate, pricePerNight, settings.IsVatEnabled ? settings.VatPercentage : 0m);
        }

        // the extras go on the bill with their price at booking time, so the checkout charges them and the admin sees them
        // each extra has its own VAT pct, the rooms above use the global one
        foreach (var (extra, quantity) in extras.Value)
        {
            var vatPercentage = settings.IsVatEnabled ? extra.VatPercentage : 0m;
            var unitPrice = PriceCalculator.InclusiveOfVat(extra.Price, settings.IsVatEnabled, extra.VatPercentage);
            // ponytail: a free extra gets no line, a bill line needs a price, add a zero price line when the kitchen needs to see free extras
            if (unitPrice == 0m)
                continue;

            var cadence = (SharedCadence)extra.Cadence;
            booking.AddBillLine(
                DescribeExtra(extra, quantity, request.Adults),
                ExtraServicePricing.Units(cadence, extra.IsPerPerson, quantity, request.Adults),
                unitPrice,
                vatPercentage,
                extra.Id);
        }

        if (!string.IsNullOrWhiteSpace(request.PromotionCode))
        {
            var promoCode = request.PromotionCode.Trim().ToUpperInvariant();
            var promo = await dbContext.PromotionCodes
                .FirstOrDefaultAsync(x => !x.IsDeleted && x.Code == promoCode, ctx);

            if (promo is null)
                return Result.NotFound($"Promotion code '{request.PromotionCode}' was not found.");

            if (!promo.IsActive)
                return Result.Invalid(new ValidationError(nameof(request.PromotionCode), $"Promotion code '{promo.Code}' is not active."));

            var today = EstateClock.Today();
            if (today < promo.ValidFrom)
                return Result.Invalid(new ValidationError(nameof(request.PromotionCode), $"Promotion code '{promo.Code}' is not yet valid."));

            if (today > promo.ValidTo)
                return Result.Invalid(new ValidationError(nameof(request.PromotionCode), $"Promotion code '{promo.Code}' has expired."));

            if (!string.IsNullOrWhiteSpace(promo.EmailRestriction))
            {
                if (string.IsNullOrWhiteSpace(guest.Email) ||
                    !promo.EmailRestriction.Equals(guest.Email.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return Result.Invalid(new ValidationError(nameof(request.PromotionCode), $"Promotion code '{promo.Code}' is not valid for this email address."));
                }
            }

            var eligibleBookingRooms = booking.Rooms.Where(br =>
                promo.AppliesTo == PromotionAppliesTo.AllRates
                || (promo.AppliesTo == PromotionAppliesTo.NonRefundable && br.CancellationPolicy == CancellationPolicy.NonRefundable))
                .ToList();

            if (eligibleBookingRooms.Count == 0)
            {
                return Result.Invalid(new ValidationError(nameof(request.PromotionCode),
                    promo.AppliesTo == PromotionAppliesTo.NonRefundable
                        ? $"Promotion code '{promo.Code}' only applies to non-refundable rates."
                        : $"Promotion code '{promo.Code}' is not applicable to the selected rooms."));
            }

            var eligibleAmountsExclVat = eligibleBookingRooms
                .Select(br => netPricePerNightByRoomId[br.Room.Id] * nights)
                .ToList();

            var roomDiscounts = PriceCalculator.DistributePromotionDiscount(
                eligibleAmountsExclVat,
                promo.DiscountType,
                promo.Value,
                settings.IsVatEnabled,
                settings.VatPercentage);

            var pairs = eligibleBookingRooms.Zip(roomDiscounts, (room, discount) => (room, discount)).ToList();
            booking.ApplyPromotionCode(promo, pairs);
        }

        // guest and booking are saved together, one SaveChanges is atomic
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync(ctx);

        return Result.Created(new BookingResponse.Create
        {
            BookingId = booking.Id,
            BookingNumber = booking.BookingNumber,
            TotalAmount = booking.AmountDue,
        });
    }

    /// <summary>
    /// The extras of the request with their quantity, each one must be active and fit the stay,
    /// eg breakfast for at most the nb of nights since it is never served on the arrival day.
    /// </summary>
    private async Task<Result<List<(ExtraService Extra, int Quantity)>>> LoadExtrasAsync(
        BookingRequest.Create request, List<Rate> rates, int nights, CancellationToken ctx)
    {
        if (request.Extras.Count == 0)
            return Result.Success(new List<(ExtraService, int)>());

        var ids = request.Extras.Select(x => x.ExtraServiceId).ToList();
        var extras = await dbContext.ExtraServices
            .AsNoTracking()
            .Where(x => !x.IsDeleted && x.IsActive && ids.Contains(x.Id))
            .ToListAsync(ctx);

        var picked = new List<(ExtraService, int)>();
        foreach (var selection in request.Extras)
        {
            var extra = extras.SingleOrDefault(x => x.Id == selection.ExtraServiceId);
            if (extra is null)
                return Result.Invalid(new ValidationError("One of the selected extras is no longer available."));

            // ! already in the rate of every picked room, the guest would pay it twice
            if (rates.All(r => r.IncludedServices.Any(s => s.Id == extra.Id)))
                return Result.Invalid(new ValidationError($"{extra.Name} is already included in the selected rate."));

            var max = ExtraServicePricing.MaxQuantity((SharedCadence)extra.Cadence, extra.IsPerPerson, nights, request.Adults);
            if (selection.Quantity > max)
                return Result.Invalid(new ValidationError($"{extra.Name} can be added at most {max} times for this stay."));

            picked.Add((extra, selection.Quantity));
        }

        return Result.Success(picked);
    }

    // eg "Breakfast · 3 nights × 2 guests", english like the other bill lines the admin types in
    private static string DescribeExtra(ExtraService extra, int quantity, int adults)
    {
        static string Count(int n, string word) => $"{n} {word}{(n == 1 ? "" : "s")}";

        return (extra.Cadence, extra.IsPerPerson) switch
        {
            (ChargeCadence.PerNight, true) => $"{extra.Name} · {Count(quantity, "night")} × {Count(adults, "guest")}",
            (ChargeCadence.PerNight, false) => $"{extra.Name} · {Count(quantity, "night")}",
            (_, true) => $"{extra.Name} · {Count(quantity, "guest")}",
            _ => extra.Name,
        };
    }

    /// <summary>
    /// Reuses the guest with the same email and updates the details with the latest ones, or creates a new guest.
    /// </summary>
    private async Task<Guest> UpsertGuestAsync(GuestRequest.Create request, CancellationToken ctx)
    {
        var email = request.Email.Trim();
        var name = $"{request.FirstName.Trim()} {request.LastName.Trim()}";
        var phone = request.PhoneNumber.Trim();
        var address = new GuestAddress(request.AddressLine1, request.AddressLine2, request.Country);

        var guest = await dbContext.Guests.SingleOrDefaultAsync(x => x.Email == email, ctx);
        if (guest is null)
        {
            return new Guest(name, email, phone, address);
        }

        guest.Name = name;
        guest.Phone = phone;
        guest.ChangeAddress(address);
        return guest;
    }

    /// <summary>
    /// Loads the booking for the guest who opened the link from the confirmation, by the access token in the link.
    /// Only returned when the email matches the guest of the booking too, a wrong email and an unknown token
    /// both give the same NotFound, so nobody learns which tokens exist.
    /// </summary>
    public async Task<Result<BookingDto.GuestDetail>> GetGuestDetailAsync(BookingRequest.GuestDetail request, CancellationToken ctx = default)
    {
        var booking = await GuestBooking(request).AsNoTracking().SingleOrDefaultAsync(ctx);
        if (booking is null)
        {
            return Result.NotFound();
        }

        return Result.Success(ToGuestDetailDto(booking, EstateClock.Today()));
    }

    /// <summary>
    /// The guest cancels rooms of their booking. Allowed until the day before check-in in estate time, see <see cref="Booking.CanGuestCancel"/>.
    /// The refund is not decided here: the policy (<see cref="RefundCalculator"/>) only recommends an amount to the admin,
    /// who decides it with <see cref="DecideRefundAsync"/>. An unpaid booking has nothing to decide, so it gets 0.
    /// </summary>
    public async Task<Result<BookingDto.GuestDetail>> GuestCancelAsync(BookingRequest.GuestCancel request, CancellationToken ctx = default)
    {
        // ! tracked, unlike the detail: EF only saves what it tracks
        var booking = await GuestBooking(request).SingleOrDefaultAsync(ctx);
        if (booking is null)
        {
            return Result.NotFound();
        }

        var today = EstateClock.Today();

        // ! only the rules of the guest, the ones shared with the admin are in SaveCancellationAsync
        var rooms = new List<BookingRoom>();
        foreach (var id in request.BookingRoomIds)
        {
            var bookingRoom = FindRoom(booking, id);
            if (bookingRoom is null)
            {
                return Result.NotFound();
            }

            if (!booking.CanGuestCancel(bookingRoom, today))
            {
                return Result.Conflict("This room can no longer be cancelled online, please contact us.");
            }

            rooms.Add(bookingRoom);
        }

        // a guest may lower the nb of guests to make them fit, not raise it, extras per person were paid for the old nb
        if (request.Adults > booking.Adults)
        {
            return Result.Invalid(new ValidationError(nameof(request.Adults), $"Please enter at most {booking.Adults} guests."));
        }

        // null: the admin decides, also for a non-refundable room, with nothing left to refund there is nothing to decide
        decimal? refund = booking.PaidAmount > booking.RefundedAmount ? null : 0m;
        var cancellations = rooms.Select(x => new RoomCancellation(x, refund)).ToList();

        var saved = await SaveCancellationAsync(booking, cancellations, DateTime.UtcNow, GuestCancelReason, request.Adults, ctx);
        if (!saved.IsSuccess)
        {
            return saved;
        }

        // only after the save, so nobody gets an email about a cancellation that failed
        if (cancellationMailer is not null)
            await cancellationMailer.SendAsync(booking, rooms);

        return Result.Success(ToGuestDetailDto(booking, today));
    }

    /// <summary>
    /// Kept on each room the guest cancels, the admin sees it on the booking detail page.
    /// </summary>
    public const string GuestCancelReason = "Cancelled by the guest online.";

    /// <summary>
    /// ! the only way in for a guest: the token from the link AND the email of the guest, every guest action starts here
    /// Postgres compares case-sensitively, the guest may type Marie@, the domain makes lowercase hex tokens
    /// </summary>
    private IQueryable<Booking> GuestBooking(BookingRequest.GuestDetail request)
    {
        var token = request.Token.Trim().ToLowerInvariant();
        var email = request.Email.Trim().ToLowerInvariant();

        return dbContext.Bookings
            .AsSplitQuery()
            .Include(x => x.Guest)
            .Include(x => x.Rooms)
                .ThenInclude(x => x.Room)
                    .ThenInclude(x => x.RoomType)
            .Include(x => x.Payments)
            .Include(x => x.BillLines)
            .Where(x => !x.IsDeleted && x.AccessToken == token && x.Guest.Email.ToLower() == email);
    }

    /// <summary>
    /// The most a guest can get back, the guest page caps its expected refund with it, the admin page caps its recommendation the same way.
    /// </summary>
    private static decimal GuestRefundable(Booking booking) => Math.Max(booking.PaidAmount - booking.RefundedAmount, 0m);

    private static BookingDto.GuestDetail ToGuestDetailDto(Booking booking, DateOnly today)
    {
        // same rooms and extras as the confirmation page
        var nights = booking.CheckOut.DayNumber - booking.CheckIn.DayNumber;
        return new BookingDto.GuestDetail
        {
            BookingNumber = booking.BookingNumber,
            Status = BookingStatusRule.For(booking),
            CheckIn = booking.CheckIn,
            CheckOut = booking.CheckOut,
            Adults = booking.Adults,
            Rooms = ShownRooms(booking).Select(x => new BookingDto.GuestRoomDto
            {
                Id = x.Id,
                RoomName = x.Room.RoomType.Name,
                Total = PriceCalculator.Total(x.PricePerNight, nights),
                IncludesVat = x.VatPercentage > 0m,
                MaxGuests = x.Room.RoomType.MaxGuests,
                RefundAmount = RefundCalculator.RefundAmount(x, booking.CheckIn, nights, today),
                RefundDeadlines = RefundCalculator.Deadlines(x, booking.CheckIn)
                    .Select(d => new BookingDto.RefundDeadlineDto { Until = d.Until, Percent = d.Percent })
                    .ToList(),
            }).ToList(),
            Extras = ToExtraDtos(booking),
            PaidAmount = booking.PaidAmount,
            Today = today,
            RefundableAmount = GuestRefundable(booking),
            CancellableRoomIds = booking.ActiveRooms.Where(x => booking.CanGuestCancel(x, today)).Select(x => x.Id).ToList(),
        };
    }

    /// <summary>
    /// Loads one booking with its guest, rooms and payments for the admin detail page.
    /// The rate and cancellation policy come from the copy on the booked room, not from the current rate.
    /// A deleted booking is treated as not found, a cancelled one is still returned with its cancelled rooms.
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
                GuestName = b.Guest.Name,
                GuestEmail = b.Guest.Email,
                GuestPhone = b.Guest.Phone,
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
                Name = booking.Guest.Name,
                Email = booking.Guest.Email,
                Phone = booking.Guest.Phone,
                AddressLine1 = booking.Guest.Address.AddressLine1,
                AddressLine2 = booking.Guest.Address.AddressLine2,
                Country = booking.Guest.Address.Country,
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
            var bookingRoom = FindRoom(booking, selection.BookingRoomId);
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
        var saved = await SaveCancellationAsync(booking, cancellations, cancelledAt, request.Reason, request.Adults, ctx);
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

    private static BookingRoom? FindRoom(Booking booking, int bookingRoomId)
        => booking.Rooms.SingleOrDefault(x => x.Id == bookingRoomId && !x.IsDeleted);

    /// <summary>
    /// The end of every cancellation, by the admin and by the guest: checks that the guests fit in the rooms that stay,
    /// cancels the rooms and saves. The domain checks the same again and throws, it stays the backstop.
    /// </summary>
    private async Task<Result> SaveCancellationAsync(
        Booking booking,
        IReadOnlyCollection<RoomCancellation> cancellations,
        DateTime cancelledAt,
        string reason,
        int? adults,
        CancellationToken ctx)
    {
        var remainingRooms = booking.ActiveRooms.Except(cancellations.Select(x => x.Room)).ToList();
        var capacity = remainingRooms.Sum(x => x.Room.RoomType.MaxGuests);

        // when every room goes nobody has to fit anywhere
        if (remainingRooms.Count > 0 && (adults ?? booking.Adults) > capacity)
        {
            return Result.Invalid(new ValidationError(nameof(BookingRequest.Cancel.Adults),
                $"The remaining rooms fit at most {capacity} guests, please enter the new number of guests."));
        }

        booking.CancelRooms(cancellations, cancelledAt, reason, adults);

        try
        {
            await dbContext.SaveChangesAsync(ctx);
        }
        catch (DbUpdateConcurrencyException)
        {
            // somebody else cancelled one of these rooms between loading and saving
            return Result.Conflict($"A room of booking {booking.BookingNumber} was cancelled in the meantime, please reload the booking.");
        }

        return Result.Success();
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
                GuestName = booking.Guest.Name,
                GuestEmail = booking.Guest.Email,
                BookingNumber = booking.BookingNumber,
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

        var bookingRoom = FindRoom(booking, request.BookingRoomId);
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

        var bookingRoom = FindRoom(booking, request.BookingRoomId);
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

        var bookingRoom = FindRoom(booking, request.BookingRoomId);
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

    public async Task<Result<BookingDto.Detail>> GetDetailByCheckoutSessionAsync(
        string checkoutSessionId,
        CancellationToken ctx = default)
    {
        if (string.IsNullOrWhiteSpace(checkoutSessionId))
        {
            return Result.Invalid(new ValidationError("A Stripe Checkout Session is required."));
        }

        var booking = await dbContext.Bookings
            .AsNoTracking()
            .Include(x => x.Guest)
            .Include(x => x.Rooms)
                .ThenInclude(x => x.Room)
                    .ThenInclude(x => x.RoomType)
            .Include(x => x.Payments)
            .Include(x => x.BillLines)
            .SingleOrDefaultAsync(
                x => x.Payments.Any(payment => payment.StripeCheckoutSession == checkoutSessionId),
                ctx);

        if (booking is null)
        {
            return Result.NotFound("No booking was found for this Stripe Checkout Session.");
        }

        return Result.Success(ToDetailDto(booking));
    }

    private static BookingDto.Detail ToDetailDto(Booking booking)
    {
        var nights = booking.CheckOut.DayNumber - booking.CheckIn.DayNumber;

        return new BookingDto.Detail
        {
            Id = booking.Id,
            BookingNumber = booking.BookingNumber,
            AccessToken = booking.AccessToken,
            CheckIn = booking.CheckIn,
            CheckOut = booking.CheckOut,
            Guest = new BookingDto.GuestDto
            {
                Email = booking.Guest.Email,
            },
            Rooms = ShownRooms(booking).Select(x =>
            {
                var total = PriceCalculator.Total(x.PricePerNight, nights);
                return new BookingDto.ConfirmationRoomDto
                {
                    RoomNumber = x.Room.RoomNumber,
                    // same name as on the search and room pages
                    RoomName = x.Room.RoomType.Name,
                    Total = total,
                    // from the VAT pct stored at booking time, so a later VAT change doesn't alter the breakdown
                    TotalExclVat = x.VatPercentage > 0m ? PriceCalculator.ExclusiveOfVat(total, x.VatPercentage) : null,
                };
            }).ToList(),
            IsPaid = booking.Payments.Any(x => x.PaidAt is not null),
            Extras = ToExtraDtos(booking),
            PromotionCode = booking.AppliedPromotionCode,
            PromotionDiscount = booking.PromotionDiscount,
        };
    }

    /// <summary>
    /// the guest sees the rooms still booked, or all of them when the whole booking is cancelled
    /// </summary>
    private static IEnumerable<BookingRoom> ShownRooms(Booking booking)
        => booking.IsCancelled ? booking.Rooms : booking.ActiveRooms;

    private static List<BookingDto.ExtraDto> ToExtraDtos(Booking booking)
        => booking.BillLines.Where(x => !x.IsDeleted).OrderBy(x => x.Id).Select(x => new BookingDto.ExtraDto
        {
            Description = x.Description,
            Total = x.Total,
            IncludesVat = x.VatPercentage > 0m,
        }).ToList();

    private async Task<string> GenerateBookingNumberAsync(CancellationToken ctx)
    {
        var datePrefix = DateTime.UtcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

        while (true)
        {
            var suffix = RandomNumberGenerator.GetInt32(0, 1_000_000)
                .ToString("D6", CultureInfo.InvariantCulture);
            var bookingNumber = $"{datePrefix}-SVM-{suffix}";

            if (!await dbContext.Bookings.AnyAsync(x => x.BookingNumber == bookingNumber, ctx))
            {
                return bookingNumber;
            }
        }
    }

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
                ? query.OrderByDescending(b => b.Guest.Name)
                : query.OrderBy(b => b.Guest.Name),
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
                GuestName = b.Guest.Name,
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
                GuestName = br.Booking.Guest.Name,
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
