using Microsoft.EntityFrameworkCore;
using Rise.Persistence;
using Rise.Shared.Common;
using Rise.Shared.Rooms;
using Rise.Shared.Search;
using Rise.Services.Bookings;
using Rise.Services.Common;
using Rise.Services.Pricing;
using Rise.Shared.Amenities;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Services.Identity;

namespace Rise.Services.Rooms;

/// <summary>
/// room features, reads the rooms and bookings from the db
/// </summary>
public class RoomService(
    ApplicationDbContext dbContext,
    ILanguageProvider languageProvider,
    ISessionContextProvider? sessionContextProvider = null) : IRoomService
{
    // starting point of every query, the rooms that are not deleted and whose type is open for sale, read only
    // ! every guest page goes through here, so closing a type hides its rooms from the search, the detail and the home page at once
    private IQueryable<Room> ActiveRooms => dbContext.Rooms.AsNoTracking().Where(r => !r.IsDeleted && r.RoomType.IsActive);

    /// <summary>
    /// rooms free for the whole stay, each with all its rates
    /// a rate that needs more nights than the stay is still sent with its MinNights so the guest sees why it cant be picked
    /// </summary>
    public async Task<Result<RoomResponse.Available>> GetAvailableAsync(SearchRequest.StayPeriod request, CancellationToken ctx = default)
    {
        // dates already checked by the StayPeriod validator, so never null here
        var checkIn = request.CheckIn!.Value;
        var checkOut = request.CheckOut!.Value;
        var lastNight = checkOut.AddDays(-1);
        var nights = request.Nights;
        var settings = await dbContext.GeneralSettings
            .AsNoTracking()
            .SingleAsync(item => item.Id == GeneralSettings.SingletonId, ctx);

        // the guest learns about the limits here and not only when paying, the manual booking of an admin is not limited
        if (StayLimit.Check(settings, checkIn, checkOut, sessionContextProvider?.User) is { } tooLong)
            return tooLong;

        var totalCapacity = await ActiveRooms.SumAsync(r => r.RoomType.MaxGuests, ctx);
        var totalRooms = await ActiveRooms.CountAsync(ctx);

        // if requested rooms exceeds total estate rooms, return empty rooms
        if (request.Rooms > totalRooms)
        {
            return Result.Success(new RoomResponse.Available
            {
                Rooms = [],
                TotalCapacity = totalCapacity,
                TotalRooms = totalRooms
            });
        }

        var unavailableRoomIds = UnavailableRoomIdsQuery(checkIn, checkOut);
        // * every text below is the one of the guest language, the english column when it has no translation
        var language = languageProvider.Language;

        var rows = await ActiveRooms
            .Where(r => !unavailableRoomIds.Contains(r.Id))
            .OrderBy(r => r.RoomType.Name)
            .ThenBy(r => r.RoomNumber)
            .Select(r => new
            {
                r.Id,
                RoomTypeId = r.RoomType.Id,
                // ! the guest sees the name of the type, so renaming the type shows everywhere at once
                Name = r.RoomType.Translations.Where(t => t.Language == language).Select(t => t.Name).FirstOrDefault() ?? r.RoomType.Name,
                Description = r.RoomType.Translations.Where(t => t.Language == language).Select(t => t.Description).FirstOrDefault() ?? r.RoomType.Description,
                r.RoomType.MaxGuests,
                // same order as the detail page
                PhotoUrl = r.RoomType.Photos
                    .Where(p => !p.IsDeleted)
                    .OrderBy(p => p.Position)
                    .Select(p => p.Url)
                    .FirstOrDefault(),
                // only the rates valid on the stay dates
                // the rates that fit the stay first, then the ones that need more nights, cheapest first in each group
                // so the 1st rate is the cheapest one the guest can book
                // the rates belong to the type, each free room of the type offers them
                Rates = r.RoomType.Rates
                    .Where(x => !x.IsDeleted
                        && x.IsActive
                        && (x.StartDate == null || x.StartDate <= checkIn)
                        && (x.EndDate == null || x.EndDate >= lastNight))
                    .OrderBy(x => x.MinNights > nights)
                    .ThenBy(x => x.PricePerNight)
                    .Select(x => new RateDto.Available
                    {
                        Id = x.Id,
                        Name = x.Translations.Where(t => t.Language == language).Select(t => t.Name).FirstOrDefault() ?? x.Name,
                        Description = x.Translations.Where(t => t.Language == language).Select(t => t.Description).FirstOrDefault() ?? x.Description,
                        PricePerNight = x.PricePerNight,
                        TotalPrice = PriceCalculator.Total(x.PricePerNight, nights),
                        // shared cant see the enum so a bool
                        IsRefundable = x.CancellationPolicy == CancellationPolicy.Refundable,
                        FullRefundDays = (object?)x.RefundPolicy == null ? 0 : x.RefundPolicy.FullRefundDays,
                        PartialRefundDays = (object?)x.RefundPolicy == null ? 0 : x.RefundPolicy.PartialRefundDays,
                        PartialRefundPercent = (object?)x.RefundPolicy == null ? 0 : x.RefundPolicy.PartialRefundPercent,
                        MinNights = x.MinNights,
                        StartDate = x.StartDate,
                        EndDate = x.EndDate,
                        IncludedServices = x.IncludedServices
                            .Where(s => !s.IsDeleted && s.IsActive)
                            .Select(s => new RateDto.IncludedService
                            {
                                Id = s.Id,
                                Name = s.Translations.Where(t => t.Language == language).Select(t => t.Name).FirstOrDefault() ?? s.Name,
                                Price = s.Price
                            }).ToList()
                    }).ToList()
            })
            .ToListAsync(ctx);

        var appliesVat = settings.IsVatEnabled && settings.VatPercentage > 0m;

        foreach (var rate in rows.SelectMany(row => row.Rates))
        {
            rate.PricePerNight = PriceCalculator.InclusiveOfVat(
                rate.PricePerNight,
                settings.IsVatEnabled,
                settings.VatPercentage);
            rate.TotalPrice = PriceCalculator.Total(rate.PricePerNight, nights);
            // from the total paid like the confirmation and the bill, the rounded VAT per night would make them differ
            rate.TotalPriceExclVat = appliesVat ? PriceCalculator.ExclusiveOfVat(rate.TotalPrice, settings.VatPercentage) : null;
        }

        // a room without a rate valid on the stay dates cant be booked, so it is left out
        // * one card per room type, the rates and texts belong to the type so all its free rooms share them
        // from price = 1st rate, ie the cheapest bookable for the stay, or the cheapest one when none fits
        var roomTypes = rows
            .Where(r => r.Rates.Count > 0)
            .GroupBy(r => r.RoomTypeId)
            .Select(group =>
            {
                var first = group.First();
                return new RoomDto.Available
                {
                    RoomTypeId = group.Key,
                    // already sorted by room number by the query
                    RoomIds = group.Select(r => r.Id).ToList(),
                    Name = first.Name,
                    Description = first.Description,
                    MaxGuests = first.MaxGuests,
                    PricePerNight = first.Rates[0].PricePerNight,
                    PhotoUrl = first.PhotoUrl,
                    Nights = nights,
                    TotalPrice = first.Rates[0].TotalPrice,
                    Rates = first.Rates
                };
            }).ToList();

        // suitable rooms means there exists at least one combination of request.Rooms whose capacity >= request.Adults
        // each free room counts, two free rooms of the same type are two rooms
        var freeRoomCapacities = roomTypes
            .SelectMany(t => t.RoomIds.Select(_ => t.MaxGuests))
            .ToList();
        var suitableRooms = HasSuitableCombination(freeRoomCapacities, request.Rooms, request.Adults);
        var alternativePeriods = !suitableRooms
            ? await FindAlternativeStayPeriodsAsync(request, settings, ctx)
            : [];

        return Result.Success(new RoomResponse.Available
        {
            Rooms = roomTypes,
            TotalCapacity = totalCapacity,
            TotalRooms = totalRooms,
            AlternativePeriods = alternativePeriods
        });
    }

    private static bool HasSuitableCombination(IReadOnlyList<int> roomCapacities, int targetRooms, int targetAdults)
    {
        if (roomCapacities.Count < targetRooms)
            return false;

        // ? the biggest rooms together are the best combination, no need to try them all
        return roomCapacities.OrderDescending().Take(targetRooms).Sum() >= targetAdults;
    }

    /// <summary>
    /// rooms with an active booking or active room closure that overlaps [checkIn, checkOut),
    /// used by both the main search and the alternative suggestion
    /// </summary>
    private IQueryable<int> UnavailableRoomIdsQuery(DateOnly checkIn, DateOnly checkOut)
    {
        var bookedRoomIds = dbContext.BookingRooms
            .Overlapping(checkIn, checkOut)
            .Select(br => br.Room.Id);

        var closedRoomIds = dbContext.RoomClosures
            .Where(d => !d.IsDeleted && d.IsActive
                     && d.From < checkOut && d.To >= checkIn)
            .Select(d => d.Room.Id);

        return bookedRoomIds.Union(closedRoomIds);
    }

    /// <summary>
    /// finds the next 2 available stay periods of the same length that satisfy the requested room count and capacity,
    /// searching forward from the day after the requested check-in date regardless of distance
    /// </summary>
    private async Task<List<RoomResponse.AlternativeStayPeriodDto>> FindAlternativeStayPeriodsAsync(
        SearchRequest.StayPeriod request,
        GeneralSettings settings,
        CancellationToken ctx)
    {
        var nights = request.Nights;
        var reqRooms = request.Rooms;
        var reqAdults = request.Adults;

        // load all active rooms with their active rates upfront; availability per period is checked via UnavailableRoomIdsQuery
        var activeRooms = await ActiveRooms
            .Select(r => new
            {
                r.Id,
                r.RoomType.MaxGuests,
                Rates = r.RoomType.Rates
                    .Where(x => !x.IsDeleted && x.IsActive)
                    .Select(x => new
                    {
                        x.MinNights,
                        x.PricePerNight,
                        x.StartDate,
                        x.EndDate
                    }).ToList()
            })
            .ToListAsync(ctx);

        // ! when even the biggest rooms together can't fit the guests, no period will ever work, skip the day by day scan
        var bestCapacity = activeRooms
            .Select(r => r.MaxGuests)
            .OrderDescending()
            .Take(reqRooms)
            .Sum();
        if (activeRooms.Count < reqRooms || bestCapacity < reqAdults)
            return [];

        // start searching forward from the day after the requested checkIn, or tomorrow if requested was in the past
        var today = DateOnly.FromDateTime(DateTime.Today);
        var candidateCheckIn = request.CheckIn!.Value.AddDays(1);
        if (candidateCheckIn < today)
            candidateCheckIn = today;

        var alternatives = new List<RoomResponse.AlternativeStayPeriodDto>();
        const int maxDaysToScan = 730; // scan up to 2 years ahead

        for (var day = 0; day < maxDaysToScan && alternatives.Count < 2; day++)
        {
            var curCheckIn = candidateCheckIn.AddDays(day);
            var curCheckOut = curCheckIn.AddDays(nights);
            var lastNight = curCheckOut.AddDays(-1);

            // reuse the same unavailability query as the main search so closures and bookings are always in sync
            var unavailableIds = await UnavailableRoomIdsQuery(curCheckIn, curCheckOut).ToListAsync(ctx);
            var unavailableSet = unavailableIds.ToHashSet();

            // check each room's availability and bookable rates for this period
            var availableRoomsForCandidate = new List<(int MaxGuests, decimal MinTotalPrice)>();

            foreach (var r in activeRooms)
            {
                if (unavailableSet.Contains(r.Id))
                    continue;

                // check if the room has at least one rate valid for this period
                var validRates = r.Rates
                    .Where(x => (x.StartDate == null || x.StartDate <= curCheckIn)
                        && (x.EndDate == null || x.EndDate >= lastNight)
                        && x.MinNights <= nights)
                    .ToList();

                if (validRates.Count == 0)
                    continue;

                var lowestRate = validRates.Min(x => x.PricePerNight);
                var pricePerNightIncVat = PriceCalculator.InclusiveOfVat(lowestRate, settings.IsVatEnabled, settings.VatPercentage);
                var totalPrice = PriceCalculator.Total(pricePerNightIncVat, nights);

                availableRoomsForCandidate.Add((r.MaxGuests, totalPrice));
            }

            if (availableRoomsForCandidate.Count >= reqRooms)
            {
                // find combinations that meet the adult capacity requirement
                var validCombos = Combinatorics.GetCombinations(availableRoomsForCandidate, reqRooms)
                    .Where(combo => combo.Sum(r => r.MaxGuests) >= reqAdults)
                    .ToList();

                if (validCombos.Count > 0)
                {
                    // price from: cheapest combination of reqRooms that satisfies the capacity
                    var startingPrice = validCombos.Min(combo => combo.Sum(r => r.MinTotalPrice));
                    alternatives.Add(new RoomResponse.AlternativeStayPeriodDto
                    {
                        CheckIn = curCheckIn,
                        CheckOut = curCheckOut,
                        Nights = nights,
                        PriceFrom = startingPrice
                    });
                }
            }
        }

        return alternatives;
    }

    /// <summary>
    /// one room for the detail page, NotFound when the id is unknown or the room is deleted
    /// </summary>
    public async Task<Result<RoomDto.Detail>> GetDetailAsync(int roomId, CancellationToken ctx = default)
    {
        var row = await ActiveRooms
            .Where(r => r.Id == roomId)
            .Select(r => new
            {
                Detail = new RoomDto.Detail
                {
                    Id = r.Id,
                    Name = r.RoomType.Name,
                    Description = r.RoomType.Description,
                    MaxGuests = r.RoomType.MaxGuests,
                    // the gallery order chosen by the admin, the first photo is the one of the room card
                    PhotoUrls = r.RoomType.Photos
                        .Where(p => !p.IsDeleted)
                        .OrderBy(p => p.Position)
                        .Select(p => p.Url)
                        .ToList(),
                    SizeInSquareMeters = r.RoomType.SizeInSquareMeters,
                    View = r.RoomType.View,
                    Policies = r.RoomType.Policies,
                },
                // the beds and amenities belong to the room type, shared by all its rooms
                // all languages are read, the one of the guest is picked below with the default language as fallback
                r.RoomType.Translations,
                // an inactive amenity stays assigned to the type but is hidden from the guest
                Amenities = r.RoomType.Amenities
                    .Where(a => !a.IsDeleted && a.IsActive)
                    .Select(a => new
                    {
                        a.Icon,
                        Names = a.Translations.Select(t => new { t.Language, t.Name }).ToList(),
                    })
                    .ToList(),
            })
            .SingleOrDefaultAsync(ctx);

        if (row is null)
            return Result.NotFound($"Room with ID '{roomId}' was not found.");

        var language = languageProvider.Language;
        var room = row.Detail;
        // * a translated text replaces the english one, a missing text keeps it
        var texts = row.Translations.FirstOrDefault(t => t.Language == language);
        room.Name = texts?.Name ?? room.Name;
        room.Description = texts?.Description ?? room.Description;
        room.View = texts?.View ?? room.View;
        room.Policies = texts?.Policies ?? room.Policies;
        // ! only the rows with beds, a row with only a translated name must not hide the english beds
        room.BedConfiguration = Translations.Pick(row.Translations.Where(t => t.BedConfiguration is not null), t => t.Language, t => t.BedConfiguration!, language);
        room.Amenities = row.Amenities
            .Select(a => new AmenityDto.Index
            {
                Name = Translations.Pick(a.Names, n => n.Language, n => n.Name, language)!,
                Icon = a.Icon,
            })
            .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return Result.Success(room);
    }

    /// <summary>
    /// the first rooms for the landing page, at most request.Take, with the total nb of rooms
    /// </summary>
    public async Task<Result<RoomResponse.List>> GetListAsync(RoomRequest.List request, CancellationToken ctx = default)
    {
        // all the rooms, not only the ones sent back, so the page can link to the others
        var totalCount = await ActiveRooms.CountAsync(ctx);
        var totalCapacity = await ActiveRooms.SumAsync(r => r.RoomType.MaxGuests, ctx);

        var language = languageProvider.Language;

        // the rooms are seeded in display order, so the id keeps that order
        var rooms = await ActiveRooms
            .OrderBy(r => r.Id)
            .Take(request.Take)
            .Select(r => new RoomDto.Summary
            {
                Id = r.Id,
                // the text of the guest language, the english column when it has no translation
                Name = r.RoomType.Translations.Where(t => t.Language == language).Select(t => t.Name).FirstOrDefault() ?? r.RoomType.Name,
                Description = r.RoomType.Translations.Where(t => t.Language == language).Select(t => t.Description).FirstOrDefault() ?? r.RoomType.Description,
                MaxGuests = r.RoomType.MaxGuests,
                // "from" price = cheapest rate, the cast to decimal? gives null when the room has no rate instead of 0
                FromPrice = r.RoomType.Rates
                    .Where(x => !x.IsDeleted && x.IsActive)
                    .OrderBy(x => x.PricePerNight)
                    .Select(x => (decimal?)x.PricePerNight)
                    .FirstOrDefault(),
                // same order as the detail page
                PhotoUrls = r.RoomType.Photos
                    .Where(p => !p.IsDeleted)
                    .OrderBy(p => p.Position)
                    .Select(p => p.Url)
                    .ToList()
            })
            .ToListAsync(ctx);

        return Result.Success(new RoomResponse.List
        {
            Rooms = rooms,
            TotalCount = totalCount,
            TotalCapacity = totalCapacity
        });
    }
}

