using System.Security.Claims;
using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.Identity;
using Rise.Services.Rooms;
using Rise.Services.Tests.Fakers;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Identity;
using Rise.Shared.Rooms;
using Rise.Shared.Search;

namespace Rise.Services.Tests.Rooms;

/// <summary>
/// tests for the availability search of <see cref="RoomService"/>
/// a postgres db filled for each test, so the overlap query and the rate sort really translate to sql
/// </summary>
[Collection(DatabaseCollection.Name)]
public class RoomServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // the 2 rooms of every test, the double one is booked from the 10th to the 12th of october
    private const string DoubleRoom = "Double Room";
    private const string SingleRoom = "Single Room";

    /// <summary>
    /// fresh db with 2 rooms and 1 booking of the double room from oct 10 to oct 12
    /// </summary>
    private async Task<ApplicationDbContext> CreateSeededDbContextAsync(Action<Room, Booking>? tweak = null, Action<Room, Room, Booking>? tweakRooms = null)
    {
        var dbContext = database.CreateDbContext();
        dbContext.GeneralSettings.Add(new GeneralSettings(false, 0m));

        // the expensive rate is added first on purpose, the service must still sort them cheapest first
        var doubleRoom = new Room("102", new RoomType(DoubleRoom, "Spacious room with a double bed."));
        doubleRoom.RoomType.AddRate("Fully refundable", 139m, "100% refund until 7 days before");
        var doubleRate = doubleRoom.RoomType.AddRate("Non-refundable", 109m, "No refund after booking");
        doubleRoom.RoomType.AddPhoto("https://example.com/double-1.jpg");
        doubleRoom.RoomType.AddPhoto("https://example.com/double-2.jpg");
        doubleRoom.RoomType.SizeInSquareMeters = 25;
        doubleRoom.RoomType.View = "Garden view";
        doubleRoom.RoomType.Policies = "A baby cot is available on request.";
        // the beds and amenities belong to the room type, english and dutch, no french on purpose
        doubleRoom.RoomType.SetBedConfiguration("en", "Double bed");
        doubleRoom.RoomType.SetBedConfiguration("nl", "Tweepersoonsbed");
        // added out of alphabetical order on purpose, the service must sort them by name
        var wifi = new Amenity("Wi-Fi", "fa-wifi");
        wifi.SetName("nl", "Wifi");
        var hairdryer = new Amenity("Hairdryer", "fa-wind");
        hairdryer.SetName("nl", "Haardroger");
        doubleRoom.RoomType.AddAmenity(wifi);
        doubleRoom.RoomType.AddAmenity(hairdryer);

        // no photo, characteristics or amenities on purpose, to check the dto gets empty values
        var singleRoom = new Room("101", new RoomType(SingleRoom, "Cosy room with a single bed.", maxGuests: 1));
        singleRoom.RoomType.AddRate("Standard", 79m);

        var guest = new Guest("Jan Janssens", "jan.janssens@example.com", "+32 470 12 34 56",
            new GuestAddress("Koningstraat 12", null, "Belgium"));
        var booking = new Booking("20261001-0001", guest, new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 12), 2);
        booking.AddRoom(doubleRoom, doubleRate);

        // lets a test change the data before saving, eg mark the booking as deleted
        tweak?.Invoke(doubleRoom, booking);
        tweakRooms?.Invoke(doubleRoom, singleRoom, booking);

        dbContext.Rooms.AddRange(doubleRoom, singleRoom);
        dbContext.Guests.Add(guest);
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync();

        return dbContext;
    }

    // shortcut to build the stay we search for
    private static SearchRequest.StayPeriod Stay(int checkInDay, int checkOutDay) => new()
    {
        CheckIn = new DateOnly(2026, 10, checkInDay),
        CheckOut = new DateOnly(2026, 10, checkOutDay),
    };

    // names of the free rooms, easier to check than the full dtos
    private static async Task<List<string>> FreeRoomNamesAsync(ApplicationDbContext dbContext, SearchRequest.StayPeriod stay)
    {
        // the service must load what it needs from the database, not reuse the tracked entities
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(stay);
        result.IsSuccess.ShouldBeTrue();
        return result.Value.Rooms.Select(r => r.Name).ToList();
    }

    /// <summary>
    /// stays that overlap the booking of oct 10 to 12, the double room must be hidden
    /// Theory runs the same test once per InlineData line
    /// </summary>
    [Theory]
    [InlineData(10, 12)] // exactly the same nights
    [InlineData(9, 11)]  // starts before, ends in the middle
    [InlineData(11, 13)] // starts in the middle, ends after
    [InlineData(8, 14)]  // covers the whole booking
    [InlineData(11, 12)] // inside the booking
    public async Task HideARoomBookedDuringTheStay(int checkInDay, int checkOutDay)
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        var names = await FreeRoomNamesAsync(dbContext, Stay(checkInDay, checkOutDay));

        // assert, only the single room is left
        names.ShouldBe(new[] { SingleRoom });
    }

    /// <summary>
    /// stays that only touch the booking, same day turnover is allowed
    /// </summary>
    [Theory]
    [InlineData(12, 14)] // arrives the day the other guest leaves
    [InlineData(8, 10)]  // leaves the day the other guest arrives
    [InlineData(20, 22)] // far after
    public async Task ShowARoomWhenTheStayDoesNotOverlap(int checkInDay, int checkOutDay)
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        var names = await FreeRoomNamesAsync(dbContext, Stay(checkInDay, checkOutDay));

        // assert, both rooms, sorted by name
        names.ShouldBe(new[] { DoubleRoom, SingleRoom });
    }

    [Fact]
    public async Task ReturnOnlyRatesThatCoverTheWholeStayAndKeepOverlappingRates()
    {
        await using var dbContext = await CreateSeededDbContextAsync((room, _) =>
            {
                room.RoomType.AddRate("October offer", 99m, validFrom: new DateOnly(2026, 10, 1), validTo: new DateOnly(2026, 10, 21));
                room.RoomType.AddRate("November offer", 89m, validFrom: new DateOnly(2026, 11, 1), validTo: new DateOnly(2026, 11, 30));
            });
        dbContext.ChangeTracker.Clear();

        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(Stay(20, 22));

        result.IsSuccess.ShouldBeTrue();
        var rates = result.Value.Rooms.Single(room => room.Name == DoubleRoom).Rates;
        rates.Select(rate => rate.Name).ShouldContain("October offer");
        rates.Select(rate => rate.Name).ShouldNotContain("November offer");
        rates.Count().ShouldBe(3);
    }

    /// <summary>
    /// a soft deleted booking does not block the room anymore
    /// </summary>
    [Fact]
    public async Task IgnoreDeletedBookings()
    {
        // arrange, same data but the booking is flagged as deleted
        await using var dbContext = await CreateSeededDbContextAsync((_, booking) => booking.IsDeleted = true);

        // act
        var names = await FreeRoomNamesAsync(dbContext, Stay(10, 12));

        // assert
        names.ShouldBe(new[] { DoubleRoom, SingleRoom });
    }

    /// <summary>
    /// 2 rooms in 1 booking and only the double one is cancelled, it can be found again and the other stays taken
    /// </summary>
    [Fact]
    public async Task OnlyFreeTheCancelledRoomOfABooking()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();
        var booking = await dbContext.Bookings.Include(x => x.Rooms).SingleAsync();
        var single = await dbContext.Rooms.Include(x => x.RoomType).ThenInclude(x => x.Rates).SingleAsync(x => x.RoomType.Name == SingleRoom);
        booking.AddRoom(single, single.RoomType.Rates.Single());
        await dbContext.SaveChangesAsync();
        (await FreeRoomNamesAsync(dbContext, Stay(10, 12))).ShouldBeEmpty();

        // act, the search cleared the tracked entities, so the booking is loaded again
        booking = await dbContext.Bookings.Include(x => x.Rooms).ThenInclude(x => x.Room).ThenInclude(x => x.RoomType).SingleAsync();
        booking.CancelRooms(
            [new RoomCancellation(booking.Rooms.Single(x => x.Room.RoomType.Name == DoubleRoom), 0m)],
            DateTime.UtcNow,
            "Guest is ill",
            adults: 1);
        await dbContext.SaveChangesAsync();
        var names = await FreeRoomNamesAsync(dbContext, Stay(10, 12));

        // assert
        names.ShouldBe(new[] { DoubleRoom });
    }

    /// <summary>
    /// a cancelled booking does not block the room anymore
    /// </summary>
    [Fact]
    public async Task IgnoreCancelledBookings()
    {
        // arrange, same data but the booking is cancelled
        await using var dbContext = await CreateSeededDbContextAsync((_, booking) => booking.CancelRooms(booking.Rooms.Select(x => new RoomCancellation(x, 0m)).ToList(), DateTime.UtcNow, "Guest is ill"));

        // act
        var names = await FreeRoomNamesAsync(dbContext, Stay(10, 12));

        // assert
        names.ShouldBe(new[] { DoubleRoom, SingleRoom });
    }

    /// <summary>
    /// a soft deleted room is never shown, even when it's free
    /// </summary>
    [Fact]
    public async Task HideDeletedRooms()
    {
        // arrange, the double room is deleted
        await using var dbContext = await CreateSeededDbContextAsync((room, _) => room.IsDeleted = true);

        // act, dates where the double room would be free
        var names = await FreeRoomNamesAsync(dbContext, Stay(20, 22));

        // assert
        names.ShouldBe(new[] { SingleRoom });
    }

    /// <summary>
    /// the dto gets the price of the rate and the first photo
    /// </summary>
    [Fact]
    public async Task FillTheRoomDetails()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(Stay(20, 22));

        // assert, Single finds the one room with that name
        var rooms = result.Value.Rooms.ToList();

        var doubleRoom = rooms.Single(r => r.Name == DoubleRoom);
        doubleRoom.Description.ShouldBe("Spacious room with a double bed.");
        doubleRoom.MaxGuests.ShouldBe(2);
        doubleRoom.PricePerNight.ShouldBe(109m);
        doubleRoom.PhotoUrl.ShouldBe("https://example.com/double-1.jpg");

        // no photo means a null url, the card shows its placeholder then
        rooms.Single(r => r.Name == SingleRoom).PhotoUrl.ShouldBeNull();
    }

    /// <summary>
    /// each room gets the nb of nights and the total of the stay
    /// </summary>
    [Fact]
    public async Task FillTheTotalPriceOfTheStay()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act, oct 20 to 23 is 3 nights
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(Stay(20, 23));

        // assert, 109 x 3 for the double room and 79 x 3 for the single one
        var rooms = result.Value.Rooms.ToList();
        rooms.ShouldAllBe(r => r.Nights == 3);
        rooms.Single(r => r.Name == DoubleRoom).TotalPrice.ShouldBe(327m);
        rooms.Single(r => r.Name == SingleRoom).TotalPrice.ShouldBe(237m);
    }

    [Fact]
    public async Task IncludeVatInPricesReturnedForRoomSearch()
    {
        await using var dbContext = await CreateSeededDbContextAsync();
        var settings = await dbContext.GeneralSettings.SingleAsync();
        settings.Update(true, 20m);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(Stay(20, 22));

        result.IsSuccess.ShouldBeTrue();
        var doubleRoom = result.Value.Rooms.Single(room => room.Name == DoubleRoom);
        var cheapestRate = doubleRoom.Rates.First();
        cheapestRate.PricePerNight.ShouldBe(130.80m);
        cheapestRate.TotalPrice.ShouldBe(261.60m);
        doubleRoom.PricePerNight.ShouldBe(130.80m);
        doubleRoom.TotalPrice.ShouldBe(261.60m);
        // 109 x 2 nights without VAT, only informational
        cheapestRate.TotalPriceExclVat.ShouldBe(218m);
    }

    /// <summary>
    /// no VAT-exclusive amount is sent when VAT is disabled or 0, the prices are the stored ones
    /// </summary>
    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, 0)]
    public async Task NotSendAVatExclusiveTotalWhenVatDoesNotApply(bool isVatEnabled, int vatPercentage)
    {
        await using var dbContext = await CreateSeededDbContextAsync();
        var settings = await dbContext.GeneralSettings.SingleAsync();
        settings.Update(isVatEnabled, vatPercentage);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(Stay(20, 22));

        result.IsSuccess.ShouldBeTrue();
        var rates = result.Value.Rooms.SelectMany(room => room.Rates).ToList();
        rates.ShouldAllBe(rate => rate.TotalPriceExclVat == null);
        rates.First().TotalPrice.ShouldBe(218m);
    }

    /// <summary>
    /// all the rates of a room come back, cheapest first, each with its total for the stay
    /// </summary>
    [Fact]
    public async Task ReturnAllRatesCheapestFirst()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act, oct 20 to 23 is 3 nights
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(Stay(20, 23));

        // assert, 2 rates for the double room, sorted even though the expensive one was added first
        var rates = result.Value.Rooms.Single(r => r.Name == DoubleRoom).Rates.ToList();
        rates.Select(r => r.Name).ShouldBe(new[] { "Non-refundable", "Fully refundable" });
        rates[0].Description.ShouldBe("No refund after booking");
        rates[0].TotalPrice.ShouldBe(327m);
        rates[1].TotalPrice.ShouldBe(417m);
    }

    [Fact]
    public async Task HideInactiveRatesAndPriceRoomsUsingOnlyActiveRates()
    {
        await using var dbContext = await CreateSeededDbContextAsync((room, _) =>
            {
                room.RoomType.Rates.Single(rate => rate.Name == "Non-refundable").IsActive = false;
            });
        dbContext.ChangeTracker.Clear();

        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(Stay(20, 23));

        var doubleRoom = result.Value.Rooms.Single(room => room.Name == DoubleRoom);
        doubleRoom.PricePerNight.ShouldBe(139m);
        doubleRoom.Rates.ShouldHaveSingleItem();
    }

    // id the db gave to a room, the tests don't know it in advance
    private static int IdOf(ApplicationDbContext dbContext, string name) =>
        dbContext.Rooms.Single(r => r.RoomType.Name == name).Id;

    /// <summary>
    /// the detail of a room has its name, description and capacity
    /// </summary>
    [Fact]
    public async Task ReturnTheRoomDetail()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(IdOf(dbContext, DoubleRoom));

        // assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe(DoubleRoom);
        result.Value.Description.ShouldBe("Spacious room with a double bed.");
        result.Value.MaxGuests.ShouldBe(2);
    }

    /// <summary>
    /// an id no room has gives NotFound, no made up room
    /// </summary>
    [Fact]
    public async Task ReturnNotFoundForAnUnknownRoom()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(9999);

        // assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    /// <summary>
    /// a deleted room is not shown anymore, so NotFound too
    /// </summary>
    [Fact]
    public async Task ReturnNotFoundForADeletedRoom()
    {
        // arrange, the double room is deleted
        await using var dbContext = await CreateSeededDbContextAsync((room, _) => room.IsDeleted = true);

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(IdOf(dbContext, DoubleRoom));

        // assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    /// <summary>
    /// the detail lists all the photos of the room, in the order they were added
    /// </summary>
    [Fact]
    public async Task ReturnTheRoomPhotosInOrder()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(IdOf(dbContext, DoubleRoom));

        // assert
        result.Value.PhotoUrls.ShouldBe(new[] { "https://example.com/double-1.jpg", "https://example.com/double-2.jpg" });
    }

    /// <summary>
    /// a room without photos gets an empty list, no made up photo
    /// </summary>
    [Fact]
    public async Task ReturnNoPhotosForARoomWithout()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(IdOf(dbContext, SingleRoom));

        // assert
        result.Value.PhotoUrls.ShouldBeEmpty();
    }

    /// <summary>
    /// the detail has the size, bed and view of the room
    /// </summary>
    [Fact]
    public async Task ReturnTheRoomCharacteristics()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(IdOf(dbContext, DoubleRoom));

        // assert
        result.Value.SizeInSquareMeters.ShouldBe(25);
        result.Value.BedConfiguration.ShouldBe("Double bed");
        result.Value.View.ShouldBe("Garden view");
    }

    /// <summary>
    /// a room without characteristics gets nulls, no made up values
    /// </summary>
    [Fact]
    public async Task ReturnNoCharacteristicsForARoomWithout()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(IdOf(dbContext, SingleRoom));

        // assert
        result.Value.SizeInSquareMeters.ShouldBeNull();
        result.Value.BedConfiguration.ShouldBeNull();
        result.Value.View.ShouldBeNull();
    }

    /// <summary>
    /// the detail has the occupancy, pet and cot rules of the room
    /// </summary>
    [Fact]
    public async Task ReturnTheRoomPolicies()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(IdOf(dbContext, DoubleRoom));

        // assert
        result.Value.Policies.ShouldBe("A baby cot is available on request.");
    }

    /// <summary>
    /// a room without policies gets null, no made up rules
    /// </summary>
    [Fact]
    public async Task ReturnNoPoliciesForARoomWithout()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(IdOf(dbContext, SingleRoom));

        // assert
        result.Value.Policies.ShouldBeNull();
    }

    /// <summary>
    /// the amenities of the room are sorted by name, with their icon
    /// </summary>
    [Fact]
    public async Task ReturnTheRoomAmenitiesSortedByName()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(IdOf(dbContext, DoubleRoom));

        // assert
        result.Value.Amenities.Select(a => a.Name).ShouldBe(new[] { "Hairdryer", "Wi-Fi" });
        result.Value.Amenities[1].Icon.ShouldBe("fa-wifi");
    }

    /// <summary>
    /// a deleted amenity is not shown anymore
    /// </summary>
    [Fact]
    public async Task IgnoreDeletedAmenities()
    {
        // arrange, the hairdryer is deleted
        await using var dbContext = await CreateSeededDbContextAsync((room, _) => room.RoomType.Amenities.Single(a => a.DefaultName == "Hairdryer").IsDeleted = true);

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(IdOf(dbContext, DoubleRoom));

        // assert
        result.Value.Amenities.ShouldHaveSingleItem().Name.ShouldBe("Wi-Fi");
    }

    /// <summary>
    /// an inactive amenity stays assigned to the type but the guest does not see it
    /// </summary>
    [Fact]
    public async Task IgnoreInactiveAmenities()
    {
        // arrange, the hairdryer is deactivated by the admin
        await using var dbContext = await CreateSeededDbContextAsync((room, _) => room.RoomType.Amenities.Single(a => a.DefaultName == "Hairdryer").Deactivate());

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(IdOf(dbContext, DoubleRoom));

        // assert
        result.Value.Amenities.ShouldHaveSingleItem().Name.ShouldBe("Wi-Fi");
    }

    /// <summary>
    /// the beds and amenity names come in the language of the guest, sorted in that language
    /// </summary>
    [Fact]
    public async Task ReturnTheCharacteristicsInTheGuestLanguage()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider("nl")).GetDetailAsync(IdOf(dbContext, DoubleRoom));

        // assert
        result.Value.BedConfiguration.ShouldBe("Tweepersoonsbed");
        result.Value.Amenities.Select(a => a.Name).ShouldBe(new[] { "Haardroger", "Wifi" });
    }

    /// <summary>
    /// a text without translation in the language of the guest is shown in English, never left out
    /// </summary>
    [Fact]
    public async Task FallBackToEnglishForAMissingTranslation()
    {
        // arrange, nothing is translated in french
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider("fr")).GetDetailAsync(IdOf(dbContext, DoubleRoom));

        // assert
        result.Value.BedConfiguration.ShouldBe("Double bed");
        result.Value.Amenities.Select(a => a.Name).ShouldBe(new[] { "Hairdryer", "Wi-Fi" });
    }

    /// <summary>
    /// the name, description, view and policies the admin translated replace the english ones on the detail page
    /// </summary>
    [Fact]
    public async Task ReturnTheRoomTextsInTheGuestLanguage()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync((room, _) =>
            room.RoomType.SetTexts("nl", "Tweepersoonskamer", "Ruime kamer met een tweepersoonsbed.", "Tuinzicht", "Een babybedje is op aanvraag beschikbaar."));

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider("nl")).GetDetailAsync(IdOf(dbContext, DoubleRoom));

        // assert
        result.Value.Name.ShouldBe("Tweepersoonskamer");
        result.Value.Description.ShouldBe("Ruime kamer met een tweepersoonsbed.");
        result.Value.View.ShouldBe("Tuinzicht");
        result.Value.Policies.ShouldBe("Een babybedje is op aanvraag beschikbaar.");
    }

    /// <summary>
    /// each text falls back on its own, a translated name does not hide the english description or beds
    /// </summary>
    [Fact]
    public async Task FallBackToEnglishPerTextWhenOnlyTheNameIsTranslated()
    {
        // arrange, only the name in french, no french beds
        await using var dbContext = await CreateSeededDbContextAsync((room, _) =>
            room.RoomType.SetTexts("fr", "Chambre double", null, null, null));

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider("fr")).GetDetailAsync(IdOf(dbContext, DoubleRoom));

        // assert
        result.Value.Name.ShouldBe("Chambre double");
        result.Value.Description.ShouldBe("Spacious room with a double bed.");
        result.Value.Policies.ShouldBe("A baby cot is available on request.");
        result.Value.BedConfiguration.ShouldBe("Double bed");
    }

    /// <summary>
    /// the search shows the room and rate names in the guest language, an untranslated text stays english
    /// </summary>
    [Fact]
    public async Task ReturnTheSearchTextsInTheGuestLanguage()
    {
        // arrange, the non refundable rate only has a translated name
        await using var dbContext = await CreateSeededDbContextAsync((room, _) =>
        {
            room.RoomType.SetTexts("nl", "Tweepersoonskamer", null, null, null);
            room.RoomType.Rates.Single(r => r.Name == "Non-refundable").SetTranslation("nl", "Niet-terugbetaalbaar", null);
        });

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider("nl")).GetAvailableAsync(Stay(20, 22));

        // assert
        var doubleRoom = result.Value.Rooms.Single(r => r.Description == "Spacious room with a double bed.");
        doubleRoom.Name.ShouldBe("Tweepersoonskamer");
        var rate = doubleRoom.Rates.First();
        rate.Name.ShouldBe("Niet-terugbetaalbaar");
        rate.Description.ShouldBe("No refund after booking");
    }

    /// <summary>
    /// a room without amenities gets an empty list, no made up amenity
    /// </summary>
    [Fact]
    public async Task ReturnNoAmenitiesForARoomWithout()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(IdOf(dbContext, SingleRoom));

        // assert
        result.Value.Amenities.ShouldBeEmpty();
    }

    /// <summary>
    /// the list has every room with its cheapest rate as from price, a booked room is listed too
    /// </summary>
    [Fact]
    public async Task ListAllRoomsWithTheirCheapestRate()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetListAsync(new RoomRequest.List());

        // assert, 109 and not 139 for the double room, the expensive rate was added first
        result.IsSuccess.ShouldBeTrue();
        var rooms = result.Value.Rooms.ToList();
        rooms.Count.ShouldBe(2);
        rooms.Single(r => r.Name == DoubleRoom).FromPrice.ShouldBe(109m);
        rooms.Single(r => r.Name == DoubleRoom).Description.ShouldBe("Spacious room with a double bed.");
        rooms.Single(r => r.Name == SingleRoom).FromPrice.ShouldBe(79m);
        result.Value.TotalCount.ShouldBe(2);
    }

    /// <summary>
    /// each room of the list has its photos in the order they were added, empty when it has none
    /// </summary>
    [Fact]
    public async Task ListThePhotosOfEachRoomInOrder()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetListAsync(new RoomRequest.List());

        // assert
        var rooms = result.Value.Rooms.ToList();
        rooms.Single(r => r.Name == DoubleRoom).PhotoUrls
            .ShouldBe(new[] { "https://example.com/double-1.jpg", "https://example.com/double-2.jpg" });
        rooms.Single(r => r.Name == SingleRoom).PhotoUrls.ShouldBeEmpty();
    }

    /// <summary>
    /// never more rooms than asked, the total still counts all of them
    /// </summary>
    [Fact]
    public async Task ListAtMostTheRequestedNumberOfRooms()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetListAsync(new RoomRequest.List { Take = 1 });

        // assert
        result.Value.Rooms.Count().ShouldBe(1);
        result.Value.TotalCount.ShouldBe(2);
    }

    /// <summary>
    /// take 0 sends no rooms but still the totals, the search bar only needs the limits
    /// </summary>
    [Fact]
    public async Task ReturnOnlyTheTotalsWhenTakeIsZero()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetListAsync(new RoomRequest.List { Take = 0 });

        // assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Rooms.ShouldBeEmpty();
        result.Value.TotalCount.ShouldBe(2);
        result.Value.TotalCapacity.ShouldBeGreaterThan(0);
    }

    /// <summary>
    /// a deleted room is not in the list and not in the total
    /// </summary>
    [Fact]
    public async Task SkipDeletedRoomsInTheList()
    {
        // arrange, the double room is deleted
        await using var dbContext = await CreateSeededDbContextAsync((room, _) => room.IsDeleted = true);

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetListAsync(new RoomRequest.List());

        // assert
        result.Value.Rooms.Select(r => r.Name).ShouldBe(new[] { SingleRoom });
        result.Value.TotalCount.ShouldBe(1);
    }

    /// <summary>
    /// every rate of the double room needs 5 nights, a 2 night stay still shows the room so the guest sees why it cant be booked
    /// </summary>
    [Fact]
    public async Task KeepARoomWhenTheStayIsShorterThanItsMinNights()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync((room, _) =>
            {
                foreach (var rate in room.RoomType.Rates)
                    rate.MinNights = 5;
            });

        // act, oct 20 to 22 is 2 nights
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(Stay(20, 22));

        // assert, the room is there and each rate carries its min nb of nights
        var doubleRoom = result.Value.Rooms.Single(r => r.Name == DoubleRoom);
        doubleRoom.Rates.ShouldNotBeEmpty();
        doubleRoom.Rates.ShouldAllBe(r => r.MinNights == 5);
    }

    /// <summary>
    /// the rate that needs 5 nights is still sent, after the rates that fit the stay
    /// </summary>
    [Fact]
    public async Task PutTheRatesThatNeedALongerStayLast()
    {
        // arrange, the non-refundable rate is the cheapest, so without the min nights it would come 1st
        await using var dbContext = await CreateSeededDbContextAsync((room, _) => room.RoomType.Rates.Single(r => r.Name == "Non-refundable").MinNights = 5);

        // act, 2 nights
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(Stay(20, 22));

        // assert
        var rates = result.Value.Rooms.Single(r => r.Name == DoubleRoom).Rates;
        rates.Select(r => r.Name).ShouldBe(new[] { "Fully refundable", "Non-refundable" });
    }

    /// <summary>
    /// each rate gets its min nb of nights, 1 when nothing was set
    /// </summary>
    [Fact]
    public async Task ReturnTheMinNightsOfEachRate()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync((room, _) => room.RoomType.Rates.Single(r => r.Name == "Fully refundable").MinNights = 2);

        // act, 3 nights
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(Stay(20, 23));

        // assert
        var rates = result.Value.Rooms.Single(r => r.Name == DoubleRoom).Rates.ToList();
        rates.Single(r => r.Name == "Fully refundable").MinNights.ShouldBe(2);
        rates.Single(r => r.Name == "Non-refundable").MinNights.ShouldBe(1);
    }

    /// <summary>
    /// the from price of the room is the cheapest rate the guest can book, not a cheaper one that needs a longer stay
    /// </summary>
    [Fact]
    public async Task BaseTheFromPriceOnTheBookableRates()
    {
        // arrange, the 109 rate needs 5 nights so only the 139 one fits
        await using var dbContext = await CreateSeededDbContextAsync((room, _) => room.RoomType.Rates.Single(r => r.Name == "Non-refundable").MinNights = 5);

        // act, 2 nights
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(Stay(20, 22));

        // assert, 139 x 2
        var doubleRoom = result.Value.Rooms.Single(r => r.Name == DoubleRoom);
        doubleRoom.PricePerNight.ShouldBe(139m);
        doubleRoom.TotalPrice.ShouldBe(278m);
    }

    /// <summary>
    /// a stay of exactly the min nb of nights is allowed
    /// </summary>
    [Fact]
    public async Task KeepARoomWhenTheStayEqualsItsMinNights()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync((room, _) =>
            {
                foreach (var rate in room.RoomType.Rates)
                    rate.MinNights = 2;
            });

        // act, 2 nights
        var names = await FreeRoomNamesAsync(dbContext, Stay(20, 22));

        // assert
        names.ShouldBe(new[] { DoubleRoom, SingleRoom });
    }

    /// <summary>
    /// the availability response includes the total estate capacity dynamically calculated from active rooms
    /// </summary>
    [Fact]
    public async Task IncludeTotalEstateCapacityInAvailabilityResponse()
    {
        // arrange: seeded db has DoubleRoom (2) + SingleRoom (1) = 3 total capacity
        await using var dbContext = await CreateSeededDbContextAsync();
        var stay = Stay(15, 18);

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(stay);

        // assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.TotalCapacity.ShouldBe(3);
    }

    [Fact]
    public async Task ExcludeRoomsBlockedByActiveClosure()
    {
        // arrange: close SingleRoom during Oct 15-18
        await using var dbContext = await CreateSeededDbContextAsync(tweakRooms: (doubleRoom, singleRoom, _) =>
            {
                singleRoom.AddClosure(new DateOnly(2026, 10, 14), new DateOnly(2026, 10, 19), "Maintenance");
            });

        // act: search for Oct 15-18
        var names = await FreeRoomNamesAsync(dbContext, Stay(15, 18));

        // assert: SingleRoom should be excluded due to active closure
        names.ShouldBe(new[] { DoubleRoom });
    }

    [Fact]
    public async Task IncludeRoomsBlockedByInactiveOrDeletedClosure()
    {
        // arrange: add inactive and deleted closures
        await using var dbContext = await CreateSeededDbContextAsync(tweakRooms: (doubleRoom, singleRoom, _) =>
            {
                var d1 = singleRoom.AddClosure(new DateOnly(2026, 10, 14), new DateOnly(2026, 10, 19), "Inactive");
                d1.IsActive = false;
            });

        // act
        var names = await FreeRoomNamesAsync(dbContext, Stay(15, 18));

        // assert: SingleRoom remains available
        names.ShouldBe(new[] { DoubleRoom, SingleRoom });
    }

    [Fact]
    public async Task AllowStayEndingOnSameDayClosureBegins()
    {
        // arrange: closure starts on Oct 18; guest checks out on Oct 18 (stay Oct 15-18)
        await using var dbContext = await CreateSeededDbContextAsync(tweakRooms: (doubleRoom, singleRoom, _) =>
            {
                singleRoom.AddClosure(new DateOnly(2026, 10, 18), new DateOnly(2026, 10, 20), "Maintenance");
            });

        // act: search Oct 15-18
        var names = await FreeRoomNamesAsync(dbContext, Stay(15, 18));

        // assert: guest checks out the morning closure begins, so room should still be available for that stay
        names.ShouldBe(new[] { DoubleRoom, SingleRoom });
    }

    /// <summary>
    /// when no suitable combination of rooms is available on the requested dates,
    /// the service suggests the first 2 subsequent periods where enough rooms are free
    /// </summary>
    [Fact]
    public async Task SuggestAlternativePeriodsWhenNoSuitableCombinationExists()
    {
        // arrange: double room booked jun 10-12 2027; request 2 rooms on jun 11 → only 1 room free, no 2-room combo
        await using var dbContext = await CreateSeededDbContextAsync((_, booking) => booking.IsDeleted = true); // remove the Oct 2026 seed booking
        var doubleRoom = await dbContext.Rooms.Include(r => r.RoomType).ThenInclude(r => r.Rates).SingleAsync(r => r.RoomType.Name == DoubleRoom);
        var guest = await dbContext.Guests.SingleAsync();
        var futureBooking = new Booking("20270601-0001", guest, new DateOnly(2027, 6, 10), new DateOnly(2027, 6, 12), 2);
        futureBooking.AddRoom(doubleRoom, doubleRoom.RoomType.Rates.First());
        dbContext.Bookings.Add(futureBooking);
        await dbContext.SaveChangesAsync();

        var stay = new SearchRequest.StayPeriod
        {
            CheckIn = new DateOnly(2027, 6, 11),
            CheckOut = new DateOnly(2027, 6, 12),
            Rooms = 2,
            Adults = 1,
        };
        dbContext.ChangeTracker.Clear();

        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(stay);

        result.IsSuccess.ShouldBeTrue();
        // the single free room is returned so the guest sees what's available, but no combo of 2 fits
        result.Value.Rooms.ShouldHaveSingleItem().Name.ShouldBe(SingleRoom);
        // alternatives kick in: both rooms free from jun 12 (1 night)
        var alts = result.Value.AlternativePeriods.ToList();
        alts.ShouldNotBeEmpty();
        alts[0].CheckIn.ShouldBe(new DateOnly(2027, 6, 12));
        alts[0].Nights.ShouldBe(1);
    }

    /// <summary>
    /// a period where both rooms are booked is skipped by the alternative search;
    /// the suggestion moves past all bookings rather than surfacing unavailable dates
    /// </summary>
    [Fact]
    public async Task SkipBookedDatesWhenSuggestingAlternatives()
    {
        // arrange: double booked jun 10-12 2027; single also booked jun 12-13;
        // so the first night where both rooms are free is jun 13
        await using var dbContext = await CreateSeededDbContextAsync((_, booking) => booking.IsDeleted = true); // remove the Oct 2026 seed booking
        var doubleRoom = await dbContext.Rooms.Include(r => r.RoomType).ThenInclude(r => r.Rates).SingleAsync(r => r.RoomType.Name == DoubleRoom);
        var singleRoom = await dbContext.Rooms.Include(r => r.RoomType).ThenInclude(r => r.Rates).SingleAsync(r => r.RoomType.Name == SingleRoom);
        var guest = await dbContext.Guests.SingleAsync();
        var guest2 = new Guest("Marie Dupont", "marie@example.com", "+32 470 99 88 77",
            new GuestAddress("Rue de la Loi 1", null, "Belgium"));
        var bookingDouble = new Booking("20270601-0001", guest, new DateOnly(2027, 6, 10), new DateOnly(2027, 6, 12), 2);
        bookingDouble.AddRoom(doubleRoom, doubleRoom.RoomType.Rates.First());
        var bookingSingle = new Booking("20270601-0002", guest2, new DateOnly(2027, 6, 12), new DateOnly(2027, 6, 13), 1);
        bookingSingle.AddRoom(singleRoom, singleRoom.RoomType.Rates.First());
        dbContext.Guests.Add(guest2);
        dbContext.Bookings.AddRange(bookingDouble, bookingSingle);
        await dbContext.SaveChangesAsync();

        // search for 2 rooms on jun 11 (double booked) → only 1 room free, no 2-room combo
        var stay = new SearchRequest.StayPeriod
        {
            CheckIn = new DateOnly(2027, 6, 11),
            CheckOut = new DateOnly(2027, 6, 12),
            Rooms = 2,
            Adults = 1,
        };
        dbContext.ChangeTracker.Clear();

        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(stay);

        result.IsSuccess.ShouldBeTrue();
        var alts = result.Value.AlternativePeriods.ToList();
        alts.ShouldNotBeEmpty();
        // jun 12 is blocked too (single room booking overlaps 12-13); first free period for 2 rooms is jun 13
        alts[0].CheckIn.ShouldBe(new DateOnly(2027, 6, 13));
    }

    [Fact]
    public async Task SuggestNoAlternativeWhenTheRoomsCanNeverFitTheGuests()
    {
        // the double and the single room together fit 3 guests, 4 can never be placed
        await using var dbContext = await CreateSeededDbContextAsync();
        var stay = new SearchRequest.StayPeriod
        {
            CheckIn = new DateOnly(2027, 6, 11),
            CheckOut = new DateOnly(2027, 6, 12),
            Rooms = 2,
            Adults = 4,
        };
        dbContext.ChangeTracker.Clear();

        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(stay);

        result.IsSuccess.ShouldBeTrue();
        result.Value.AlternativePeriods.ShouldBeEmpty();
    }

    [Fact]
    public async Task ShowTheNameOfTheRoomTypeToTheGuest()
    {
        // the admin renamed the type after the room was created
        await using var dbContext = await CreateSeededDbContextAsync((room, _) => room.RoomType.Name = "Garden Suite");

        var doubleRoomId = dbContext.Rooms.Single(r => r.RoomNumber == "102").Id;
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(doubleRoomId);

        result.Value.Name.ShouldBe("Garden Suite");
    }

    /// <summary>
    /// the admin closed the type of the double room for sale, the guest does not find it anymore
    /// </summary>
    [Fact]
    public async Task HideRoomsOfAClosedRoomTypeFromTheSearch()
    {
        // arrange, the type of the double room is closed for sale
        await using var dbContext = await CreateSeededDbContextAsync((room, _) => room.RoomType.Deactivate());

        // act, dates where the double room would be free
        var names = await FreeRoomNamesAsync(dbContext, Stay(20, 22));

        // assert
        names.ShouldBe(new[] { SingleRoom });
    }

    /// <summary>
    /// a closed type does not count in the capacity of the estate either, else the guest would search for rooms that cannot be booked
    /// </summary>
    [Fact]
    public async Task LeaveRoomsOfAClosedRoomTypeOutOfTheEstateCapacity()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync((room, _) => room.RoomType.Deactivate());

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(Stay(20, 22));

        // assert, only the single room is left
        result.Value.TotalRooms.ShouldBe(1);
        result.Value.TotalCapacity.ShouldBe(1);
    }

    /// <summary>
    /// the detail page of a room of a closed type is not reachable anymore
    /// </summary>
    [Fact]
    public async Task ReturnNotFoundForARoomOfAClosedRoomType()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync((room, _) => room.RoomType.Deactivate());

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetDetailAsync(IdOf(dbContext, DoubleRoom));

        // assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    /// <summary>
    /// the home page does not show a room of a closed type
    /// </summary>
    [Fact]
    public async Task SkipRoomsOfAClosedRoomTypeInTheList()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync((room, _) => room.RoomType.Deactivate());

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetListAsync(new RoomRequest.List());

        // assert
        result.Value.Rooms.Select(r => r.Name).ShouldBe(new[] { SingleRoom });
        result.Value.TotalCount.ShouldBe(1);
    }

    // adds a second room of the double type, room 103, so the type has 2 rooms
    private static async Task AddSecondDoubleRoomAsync(ApplicationDbContext dbContext)
    {
        var doubleType = await dbContext.RoomTypes.SingleAsync(t => t.Name == DoubleRoom);
        dbContext.Rooms.Add(new Room("103", doubleType));
        await dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// two free rooms of the same type give one result, with both rooms in it sorted by number
    /// </summary>
    [Fact]
    public async Task GroupTheFreeRoomsOfATypeInOneResult()
    {
        // arrange, the double type gets a second room
        await using var dbContext = await CreateSeededDbContextAsync();
        await AddSecondDoubleRoomAsync(dbContext);
        var roomIds = dbContext.Rooms.Where(r => r.RoomType.Name == DoubleRoom).OrderBy(r => r.RoomNumber).Select(r => r.Id).ToList();

        // act, dates where both double rooms are free
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(Stay(20, 22));

        // assert, one result per type and the double one knows its 2 rooms
        result.Value.Rooms.Select(r => r.Name).ShouldBe(new[] { DoubleRoom, SingleRoom });
        var doubleType = result.Value.Rooms.Single(r => r.Name == DoubleRoom);
        doubleType.RoomIds.ShouldBe(roomIds);
        doubleType.RoomTypeId.ShouldBe(dbContext.RoomTypes.Single(t => t.Name == DoubleRoom).Id);
    }

    /// <summary>
    /// a booked room of the type is left out of its rooms, the type stays in the results with the free one
    /// </summary>
    [Fact]
    public async Task KeepOnlyTheFreeRoomsOfAType()
    {
        // arrange, room 102 is booked from the 10th to the 12th, room 103 is free
        await using var dbContext = await CreateSeededDbContextAsync();
        await AddSecondDoubleRoomAsync(dbContext);
        var room103 = dbContext.Rooms.Single(r => r.RoomNumber == "103").Id;

        // act, the booked nights
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(Stay(10, 12));

        // assert
        result.Value.Rooms.Single(r => r.Name == DoubleRoom).RoomIds.ShouldBe(new[] { room103 });
    }

    /// <summary>
    /// 2 rooms of the same type can host the group together, so no other dates are suggested
    /// </summary>
    [Fact]
    public async Task CountEveryFreeRoomOfATypeToFitTheGroup()
    {
        // arrange, the 2 double rooms sleep 4, the single room 1
        await using var dbContext = await CreateSeededDbContextAsync();
        await AddSecondDoubleRoomAsync(dbContext);
        var stay = Stay(20, 22);
        stay.Adults = 4;
        stay.Rooms = 2;

        // act
        dbContext.ChangeTracker.Clear();
        var result = await new RoomService(dbContext, new FakeLanguageProvider()).GetAvailableAsync(stay);

        // assert
        result.Value.AlternativePeriods.ShouldBeEmpty();
    }

    private static async Task LimitStaysToAsync(ApplicationDbContext dbContext, int maxBookingNights)
    {
        var settings = await dbContext.GeneralSettings.SingleAsync();
        settings.ChangeMaxBookingNights(maxBookingNights);
        await dbContext.SaveChangesAsync();
    }

    [Fact]
    public async Task RefuseAGuestSearchLongerThanTheMaxBookingLength()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();
        await LimitStaysToAsync(dbContext, 2);
        var guest = new FakeSessionContextProvider(new ClaimsPrincipal());

        // act
        var result = await new RoomService(dbContext, new FakeLanguageProvider(), guest).GetAvailableAsync(Stay(20, 23));

        // assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldContain(x => x.ErrorMessage.Contains("2 nights"));
    }

    [Fact]
    public async Task ReturnRoomsToAnAdminSearchingLongerThanTheMaxBookingLength()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();
        await LimitStaysToAsync(dbContext, 2);
        var admin = new FakeSessionContextProvider(new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.Role, AppRoles.Administrator)], "Test")));

        // act
        var result = await new RoomService(dbContext, new FakeLanguageProvider(), admin).GetAvailableAsync(Stay(20, 23));

        // assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Rooms.ShouldNotBeEmpty();
    }

    private static async Task SetBookingWindowAsync(ApplicationDbContext dbContext, int months)
    {
        var settings = await dbContext.GeneralSettings.SingleAsync();
        settings.ChangeBookingWindowMonths(months);
        await dbContext.SaveChangesAsync();
    }

    // a stay of 2 nights that starts the given nb of months from today
    private static SearchRequest.StayPeriod StayInMonths(int months)
    {
        var checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(months);
        return new SearchRequest.StayPeriod { CheckIn = checkIn, CheckOut = checkIn.AddDays(2), Adults = 1 };
    }

    [Fact]
    public async Task RefuseAGuestSearchBeyondTheBookingWindow()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();
        await SetBookingWindowAsync(dbContext, 1);
        var guest = new FakeSessionContextProvider(new ClaimsPrincipal());

        // act
        var result = await new RoomService(dbContext, new FakeLanguageProvider(), guest).GetAvailableAsync(StayInMonths(2));

        // assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldContain(x => x.ErrorMessage.Contains("1 months in advance"));
    }

    [Fact]
    public async Task ReturnRoomsToAGuestSearchingInsideTheBookingWindow()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();
        await SetBookingWindowAsync(dbContext, 1);
        var guest = new FakeSessionContextProvider(new ClaimsPrincipal());

        // act
        var result = await new RoomService(dbContext, new FakeLanguageProvider(), guest).GetAvailableAsync(StayInMonths(1));

        // assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Rooms.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task ReturnRoomsToAnAdminSearchingBeyondTheBookingWindow()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync();
        await SetBookingWindowAsync(dbContext, 1);
        var admin = new FakeSessionContextProvider(new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.Role, AppRoles.Administrator)], "Test")));

        // act
        var result = await new RoomService(dbContext, new FakeLanguageProvider(), admin).GetAvailableAsync(StayInMonths(2));

        // assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Rooms.ShouldNotBeEmpty();
    }
}
