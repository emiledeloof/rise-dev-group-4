using Rise.Shared.Common;
using Rise.Shared.Email;
using Rise.Services.Email;
using System.Security.Claims;
using Rise.Services.Tests.Fakers;
using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Promotions;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.Bookings;
using Rise.Services.Identity;
using Rise.Services.Payments;
using Rise.Shared.Bookings;
using Rise.Shared.Guests;
using Rise.Shared.Identity;
using Rise.Shared.PromotionCodes;

namespace Rise.Services.Tests.Bookings;

/// <summary>
/// tests for saving a booking with <see cref="BookingService.CreateAsync"/>
/// same setup as RoomServiceShould, an in memory db filled for each test
/// </summary>
public class BookingServiceShould
{
    private const string ExistingEmail = "jan.janssens@example.com";

    /// <summary>
    /// fresh db with a double room (2 rates) and a single room
    /// the double room is booked from oct 10 to oct 12 by an existing guest
    /// </summary>
    private static async Task<ApplicationDbContext> CreateSeededDbContextAsync(string databaseName, Action<Booking>? tweak = null)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: databaseName)
            .Options;

        var dbContext = new ApplicationDbContext(options);
        dbContext.GeneralSettings.Add(new GeneralSettings(false, 0m));

        var doubleRoom = new Room("102", new RoomType("Double Room"));
        var doubleRate = doubleRoom.RoomType.AddRate("Non-refundable", 109m);
        // * a new rate is non refundable, the refundable ones share the client rules
        var flexiblePolicy = new RefundPolicy("Flexible", 30, 7, 50);
        doubleRoom.RoomType.AddRate("Fully refundable", 139m).MakeRefundable(flexiblePolicy);

        var singleRoom = new Room("101", new RoomType("Single Room", maxGuests: 1));
        singleRoom.RoomType.AddRate("Standard", 79m).MakeRefundable(flexiblePolicy);
        singleRoom.RoomType.AddRate("Flexible", 99m).MakeRefundable(flexiblePolicy);

        var guest = new Guest("Jan Janssens", ExistingEmail, "+32 470 12 34 56",
            new GuestAddress("Koningstraat 12", null, "Belgium"));
        var booking = new Booking("20261001-SVM-000001", guest, new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 12), 2);
        booking.AddRoom(doubleRoom, doubleRate);

        tweak?.Invoke(booking);

        dbContext.Rooms.AddRange(doubleRoom, singleRoom);
        dbContext.Guests.Add(guest);
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync();

        return dbContext;
    }

    private static BookingService CreateService(
        ApplicationDbContext dbContext,
        string language = "en",
        ISessionContextProvider? session = null) =>
        new(dbContext, Substitute.For<IStripePaymentGateway>(), Substitute.For<IConfiguration>(), new FakeLanguageProvider(language), session);

    private static BookingAdminService CreateAdminService(ApplicationDbContext dbContext) =>
        new(dbContext, Substitute.For<IEmailService>());

    private static ISessionContextProvider AdminSession()
        => new FakeSessionContextProvider(new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.Role, AppRoles.Administrator)], "Test")));

    private static ISessionContextProvider AnonymousSession()
        => new FakeSessionContextProvider(new ClaimsPrincipal());

    private static async Task<(int RoomId, int RateId)> RoomAndRateAsync(ApplicationDbContext dbContext, string roomName, string rateName)
    {
        var room = await dbContext.Rooms.Include(x => x.RoomType).ThenInclude(x => x.Rates).SingleAsync(x => x.RoomType.Name == roomName);
        return (room.Id, room.RoomType.Rates.Single(x => x.Name == rateName).Id);
    }

    private static BookingRequest.Create Request(int checkInDay, int checkOutDay, string email, params (int RoomId, int RateId)[] rooms) => new()
    {
        CheckIn = new DateOnly(2026, 10, checkInDay),
        CheckOut = new DateOnly(2026, 10, checkOutDay),
        // 1 guest fits in every room, the capacity tests set their own nb
        Adults = 1,
        Guest = new GuestRequest.Create
        {
            FirstName = "Marie",
            LastName = "Peeters",
            Email = email,
            PhoneNumber = "+32 499 99 99 99",
            AddressLine1 = "Stationsstraat 5",
            AddressLine2 = "Bus 1",
            Country = "Belgium",
        },
        Rooms = rooms.Select(r => new BookingRequest.Create.RoomSelection { RoomId = r.RoomId, RateId = r.RateId }).ToList(),
    };

    [Fact]
    public async Task CreateBookingWithNewGuest()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(CreateBookingWithNewGuest));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");

        // act
        var result = await CreateService(dbContext).CreateAsync(Request(20, 23, "marie@example.com", single));

        // assert
        result.Status.ShouldBe(ResultStatus.Created);
        result.Value.BookingNumber.ShouldContain("-SVM-");
        result.Value.TotalAmount.ShouldBe(237m);

        var booking = await dbContext.Bookings
            .Include(x => x.Guest)
            .Include(x => x.Rooms).ThenInclude(x => x.Room).ThenInclude(x => x.RoomType)
            .SingleAsync(x => x.Id == result.Value.BookingId);
        booking.Guest.Name.ShouldBe("Marie Peeters");
        booking.Guest.Email.ShouldBe("marie@example.com");
        booking.Rooms.Single().Room.RoomType.Name.ShouldBe("Single Room");
        (await dbContext.Guests.CountAsync()).ShouldBe(2);
    }

    [Fact]
    public async Task SaveLanguageOfGuest()
    {
        // arrange, the guest uses the site in Dutch
        await using var dbContext = await CreateSeededDbContextAsync(nameof(SaveLanguageOfGuest));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");

        // act
        var result = await CreateService(dbContext, "nl").CreateAsync(Request(20, 23, "marie@example.com", single));

        // assert
        result.Status.ShouldBe(ResultStatus.Created);
        var booking = await dbContext.Bookings.SingleAsync(x => x.Id == result.Value.BookingId);
        booking.Language.ShouldBe("nl");
    }

    [Fact]
    public async Task OpenCheckoutInLanguageOfGuest()
    {
        // arrange, the guest books in Dutch
        await using var dbContext = await CreateSeededDbContextAsync(nameof(OpenCheckoutInLanguageOfGuest));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var stripe = Substitute.For<IStripePaymentGateway>();
        stripe.CreateCheckoutSessionAsync(Arg.Any<StripeCheckoutSessionRequest>(), Arg.Any<CancellationToken>())
            .Returns(new StripeCheckoutSession("cs_new", "https://checkout.stripe.com/cs_new"));
        var configuration = Substitute.For<IConfiguration>();
        configuration["Stripe:SuccessUrl"].Returns("https://localhost/success");
        configuration["Stripe:CancelUrl"].Returns("https://localhost/cancel");
        var service = new BookingService(dbContext, stripe, configuration, new FakeLanguageProvider("nl"));
        var created = await service.CreateAsync(Request(20, 23, "marie@example.com", single));

        // act
        var result = await service.CreateCheckoutSessionAsync(
            new BookingRequest.CreateCheckoutSession { BookingId = created.Value.BookingId });

        // assert
        result.IsSuccess.ShouldBeTrue();
        await stripe.Received(1).CreateCheckoutSessionAsync(
            Arg.Is<StripeCheckoutSessionRequest>(x => x.Locale == "nl"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReturnLanguageInDetail()
    {
        // arrange, the seeded booking was made in German
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnLanguageInDetail));
        var guest = await dbContext.Guests.SingleAsync();
        var single = await dbContext.Rooms.Include(x => x.RoomType).ThenInclude(x => x.Rates).SingleAsync(x => x.RoomType.Name == "Single Room");
        var booking = new Booking("20261001-SVM-000099", guest, new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 12), 1, "de");
        booking.AddRoom(single, single.RoomType.Rates.First());
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync();

        // act
        var result = await CreateAdminService(dbContext).GetDetailAsync(booking.Id);

        // assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Language.ShouldBe("de");
    }

    [Fact]
    public async Task ReuseExistingGuestWithoutChangingTheirDetails()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReuseExistingGuestWithoutChangingTheirDetails));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");

        // act, the email of the seeded Jan with spaces around it, but Marie's name, phone and address
        var result = await CreateService(dbContext).CreateAsync(Request(20, 23, $" {ExistingEmail} ", single));

        // assert, no 2nd guest and the anonymous form did not overwrite Jan
        result.Status.ShouldBe(ResultStatus.Created);
        var guest = await dbContext.Guests.Include(x => x.Bookings).SingleAsync();
        guest.Name.ShouldBe("Jan Janssens");
        guest.Phone.ShouldBe("+32 470 12 34 56");
        guest.Address.AddressLine1.ShouldBe("Koningstraat 12");
        guest.Address.AddressLine2.ShouldBeNull();
        guest.Address.Country.ShouldBe("Belgium");
        guest.Bookings.Count.ShouldBe(2);

        // what Marie typed is kept on her booking, for its bill and to reach her
        var booking = await dbContext.Bookings.SingleAsync(x => x.Id == result.Value.BookingId);
        booking.BilledName.ShouldBe("Marie Peeters");
        booking.ContactPhone.ShouldBe("+32 499 99 99 99");
        booking.BilledAddressLine1.ShouldBe("Stationsstraat 5");
        booking.BilledAddressLine2.ShouldBe("Bus 1");
        booking.BilledCountry.ShouldBe("Belgium");
    }

    /// <summary>
    /// the admin sees who booked each booking: what was typed for it, or the guest for a booking made before
    /// </summary>
    [Fact]
    public async Task ShowWhoBookedEachBookingToTheAdmin()
    {
        // arrange, the seeded booking of Jan was made before the booker was kept on the booking
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ShowWhoBookedEachBookingToTheAdmin));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var service = CreateService(dbContext);
        var created = await service.CreateAsync(Request(20, 23, ExistingEmail, single));
        var older = await dbContext.Bookings.SingleAsync(x => x.Id != created.Value.BookingId);

        // act
        var admin = CreateAdminService(dbContext);
        var marie = await admin.GetDetailAsync(created.Value.BookingId);
        var jan = await admin.GetDetailAsync(older.Id);

        // assert, same guest and email, but each booking shows its own booker
        marie.Value.Guest.Name.ShouldBe("Marie Peeters");
        marie.Value.Guest.Phone.ShouldBe("+32 499 99 99 99");
        marie.Value.Guest.AddressLine1.ShouldBe("Stationsstraat 5");
        marie.Value.Guest.Email.ShouldBe(ExistingEmail);
        jan.Value.Guest.Name.ShouldBe("Jan Janssens");
        jan.Value.Guest.Phone.ShouldBe("+32 470 12 34 56");
        jan.Value.Guest.AddressLine1.ShouldBe("Koningstraat 12");
    }

    [Fact]
    public async Task ReuseExistingGuestWhenTheEmailIsWrittenWithOtherCapitals()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReuseExistingGuestWhenTheEmailIsWrittenWithOtherCapitals));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");

        // act, the seeded jan.janssens@example.com typed with capitals
        var result = await CreateService(dbContext).CreateAsync(Request(20, 23, "Jan.Janssens@Example.COM", single));

        // assert, the booking is linked to the same guest, so all their bookings are found from one email
        result.Status.ShouldBe(ResultStatus.Created);
        var guest = await dbContext.Guests.Include(x => x.Bookings).SingleAsync();
        guest.Email.ShouldBe(ExistingEmail);
        guest.Bookings.Count.ShouldBe(2);
    }

    [Fact]
    public async Task CreateNewGuestWithTheDetailsOfTheForm()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(CreateNewGuestWithTheDetailsOfTheForm));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");

        // act
        var result = await CreateService(dbContext).CreateAsync(Request(20, 23, " marie@example.com ", single));

        // assert
        result.Status.ShouldBe(ResultStatus.Created);
        var guest = await dbContext.Guests.SingleAsync(x => x.Email == "marie@example.com");
        guest.Name.ShouldBe("Marie Peeters");
        guest.Phone.ShouldBe("+32 499 99 99 99");
        guest.Address.AddressLine1.ShouldBe("Stationsstraat 5");
        guest.Address.AddressLine2.ShouldBe("Bus 1");
        (await dbContext.Guests.CountAsync()).ShouldBe(2);
    }

    [Fact]
    public async Task UseThePriceOfTheSelectedRate()
    {
        // arrange, the flexible rate is not the first nor the cheapest
        await using var dbContext = await CreateSeededDbContextAsync(nameof(UseThePriceOfTheSelectedRate));
        var flexible = await RoomAndRateAsync(dbContext, "Single Room", "Flexible");

        // act
        var result = await CreateService(dbContext).CreateAsync(Request(20, 22, "marie@example.com", flexible));

        // assert
        result.Value.TotalAmount.ShouldBe(198m);
        var bookingRoom = await dbContext.BookingRooms.Include(x => x.Rate)
            .SingleAsync(x => x.Booking.Id == result.Value.BookingId);
        bookingRoom.Rate.Id.ShouldBe(flexible.RateId);
        bookingRoom.PricePerNight.ShouldBe(99m);
    }

    [Fact]
    public async Task IncludeVatInTheSavedBookingPriceAndTotal()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(IncludeVatInTheSavedBookingPriceAndTotal));
        var settings = await dbContext.GeneralSettings.SingleAsync();
        settings.Update(true, 20m);
        await dbContext.SaveChangesAsync();
        var standard = await RoomAndRateAsync(dbContext, "Single Room", "Standard");

        var result = await CreateService(dbContext).CreateAsync(Request(20, 23, "marie@example.com", standard));

        result.Status.ShouldBe(ResultStatus.Created);
        result.Value.TotalAmount.ShouldBe(284.40m);
        var bookingRoom = await dbContext.BookingRooms.Include(x => x.Rate)
            .SingleAsync(room => room.Booking.Id == result.Value.BookingId);
        bookingRoom.PricePerNight.ShouldBe(94.80m);
        bookingRoom.Rate.PricePerNight.ShouldBe(79m);
        bookingRoom.VatPercentage.ShouldBe(20m);
    }

    /// <summary>
    /// zero VAT is stored when VAT is disabled or 0, the price paid is the rate price
    /// </summary>
    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, 0)]
    public async Task StoreZeroVatWhenVatDoesNotApply(bool isVatEnabled, int vatPercentage)
    {
        await using var dbContext = await CreateSeededDbContextAsync($"{nameof(StoreZeroVatWhenVatDoesNotApply)}{isVatEnabled}{vatPercentage}");
        var settings = await dbContext.GeneralSettings.SingleAsync();
        settings.Update(isVatEnabled, vatPercentage);
        await dbContext.SaveChangesAsync();
        var standard = await RoomAndRateAsync(dbContext, "Single Room", "Standard");

        var result = await CreateService(dbContext).CreateAsync(Request(20, 23, "marie@example.com", standard));

        result.Value.TotalAmount.ShouldBe(237m);
        var bookingRoom = await dbContext.BookingRooms
            .SingleAsync(room => room.Booking.Id == result.Value.BookingId);
        bookingRoom.PricePerNight.ShouldBe(79m);
        bookingRoom.VatPercentage.ShouldBe(0m);
    }

    /// <summary>
    /// the confirmation page gets the total paid per room and, when VAT applied at booking time, the total without VAT
    /// </summary>
    [Theory]
    [InlineData(true, 20, 284.40, 237.0)]
    [InlineData(false, 20, 237.0, null)]
    [InlineData(true, 0, 237.0, null)]
    public async Task ReturnTheVatBreakdownStoredAtBookingTimeInTheConfirmationDetail(
        bool isVatEnabled, int vatPercentage, double expectedTotal, double? expectedTotalExclVat)
    {
        // arrange, book 3 nights in the single room at 79 per night, then the checkout session is linked
        await using var dbContext = await CreateSeededDbContextAsync(
            $"{nameof(ReturnTheVatBreakdownStoredAtBookingTimeInTheConfirmationDetail)}{isVatEnabled}{vatPercentage}");
        var settings = await dbContext.GeneralSettings.SingleAsync();
        settings.Update(isVatEnabled, vatPercentage);
        await dbContext.SaveChangesAsync();
        var standard = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var created = await CreateService(dbContext).CreateAsync(Request(20, 23, "marie@example.com", standard));
        var booking = await dbContext.Bookings.SingleAsync(x => x.Id == created.Value.BookingId);
        booking.AddPayment(created.Value.TotalAmount, "cs_test_vat");
        await dbContext.SaveChangesAsync();

        // a later change of the VAT settings doesn't change the breakdown of the booking
        settings.Update(true, 6m);
        await dbContext.SaveChangesAsync();

        // act
        var result = await CreateService(dbContext).GetDetailByCheckoutSessionAsync("cs_test_vat");

        // assert
        result.IsSuccess.ShouldBeTrue();
        var room = result.Value.Rooms.ShouldHaveSingleItem();
        room.RoomName.ShouldBe("Single Room");
        room.Total.ShouldBe((decimal)expectedTotal);
        room.TotalExclVat.ShouldBe((decimal?)expectedTotalExclVat);
        result.Value.IsPaid.ShouldBeFalse();
    }

    [Fact]
    public async Task ReturnConflictWhenRoomAlreadyBooked()
    {
        // arrange, the double room is booked from oct 10 to 12
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnConflictWhenRoomAlreadyBooked));
        var doubleRoom = await RoomAndRateAsync(dbContext, "Double Room", "Fully refundable");

        // act
        var result = await CreateService(dbContext).CreateAsync(Request(11, 13, "marie@example.com", doubleRoom));

        // assert, nothing extra saved
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.Single().ShouldContain("Double Room");
        (await dbContext.Bookings.CountAsync()).ShouldBe(1);
        (await dbContext.Guests.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task IgnoreDeletedBookingsWhenCheckingAvailability()
    {
        // arrange, the booking of the double room is deleted
        await using var dbContext = await CreateSeededDbContextAsync(
            nameof(IgnoreDeletedBookingsWhenCheckingAvailability), booking => booking.IsDeleted = true);
        var doubleRoom = await RoomAndRateAsync(dbContext, "Double Room", "Fully refundable");

        // act
        var result = await CreateService(dbContext).CreateAsync(Request(10, 12, "marie@example.com", doubleRoom));

        // assert
        result.Status.ShouldBe(ResultStatus.Created);
    }

    [Fact]
    public async Task ReturnNotFoundWhenRoomMissing()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnNotFoundWhenRoomMissing));

        // act
        var result = await CreateService(dbContext).CreateAsync(Request(20, 22, "marie@example.com", (999, 1)));

        // assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnInvalidWhenRateNotOfRoom()
    {
        // arrange, a rate of the double room with the single room
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnInvalidWhenRateNotOfRoom));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var doubleRoom = await RoomAndRateAsync(dbContext, "Double Room", "Fully refundable");

        // act
        var result = await CreateService(dbContext).CreateAsync(Request(20, 22, "marie@example.com", (single.RoomId, doubleRoom.RateId)));

        // assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        (await dbContext.Bookings.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task ReturnInvalidWhenSelectedRateIsInactive()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnInvalidWhenSelectedRateIsInactive));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var rate = await dbContext.Rates.SingleAsync(rate => rate.Id == single.RateId);
        rate.IsActive = false;

        var result = await CreateService(dbContext)
            .CreateAsync(Request(20, 22, "marie@example.com", single));

        result.Status.ShouldBe(ResultStatus.Invalid);
        (await dbContext.Bookings.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task ReturnConflictWhenTheRoomTypeIsClosedForSale()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnConflictWhenTheRoomTypeIsClosedForSale));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        // the admin closes the type while the guest is still on the booking page
        var room = await dbContext.Rooms.Include(x => x.RoomType).SingleAsync(x => x.Id == single.RoomId);
        room.RoomType.Deactivate();
        await dbContext.SaveChangesAsync();

        var result = await CreateService(dbContext)
            .CreateAsync(Request(20, 22, "marie@example.com", single));

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await dbContext.Bookings.CountAsync()).ShouldBe(1);
    }

    // ── GetIndexAsync ──────────────────────────────────────────────────────────

    [Fact]
    public async Task GetIndexReturnsAllBookings()
    {
        // arrange — db has 1 seeded booking
        await using var dbContext = await CreateSeededDbContextAsync(nameof(GetIndexReturnsAllBookings));
        var request = new BookingRequest.Index { Skip = 0, Take = 50 };

        // act
        var result = await CreateAdminService(dbContext).GetIndexAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.TotalCount.ShouldBe(1);
        result.Value.Bookings.Single().BookingNumber.ShouldContain("-SVM-");
    }

    [Fact]
    public async Task GetIndexReturnsOnlyTheBookingsOfTheGuest()
    {
        // arrange — a second guest with an own booking next to the seeded one of Jan
        await using var dbContext = await CreateSeededDbContextAsync(nameof(GetIndexReturnsOnlyTheBookingsOfTheGuest));
        var otherGuest = new Guest("Piet Peeters", "piet.peeters@example.com", "+32 470 99 99 99",
            new GuestAddress("Kerkstraat 1", null, "Belgium"));
        dbContext.Guests.Add(otherGuest);
        dbContext.Bookings.Add(new Booking("20261001-SVM-000002", otherGuest, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 3), 1));
        await dbContext.SaveChangesAsync();
        var janId = dbContext.Guests.Single(g => g.Email == ExistingEmail).Id;

        // act
        var result = await CreateAdminService(dbContext).GetIndexAsync(new BookingRequest.Index { Skip = 0, Take = 50, GuestId = janId });

        // assert
        result.Value.TotalCount.ShouldBe(1);
        result.Value.Bookings.Single().GuestName.ShouldBe("Jan Janssens");
    }

    [Fact]
    public async Task GetIndexReturnsPaidStatusWhenPaymentIsPaid()
    {
        // arrange — booking has a paid payment
        await using var dbContext = await CreateSeededDbContextAsync(
            nameof(GetIndexReturnsPaidStatusWhenPaymentIsPaid),
            booking =>
            {
                var payment = booking.AddPayment(327m);
                payment.MarkAsPaid(DateTime.UtcNow);
                payment.SetStripePaymentDetails("pi_test", "https://receipt", "visa", "4242");
            });
        var request = new BookingRequest.Index { Skip = 0, Take = 50 };

        // act
        var result = await CreateAdminService(dbContext).GetIndexAsync(request);

        // assert
        result.Value.Bookings.Single().Status.ShouldBe("Paid");
    }

    [Fact]
    public async Task GetIndexIgnoresDeletedPaymentsForTheStatus()
    {
        // arrange — the only settled payment is deleted
        await using var dbContext = await CreateSeededDbContextAsync(
            nameof(GetIndexIgnoresDeletedPaymentsForTheStatus),
            booking =>
            {
                var payment = booking.AddPayment(327m);
                payment.MarkAsPaid(DateTime.UtcNow);
                payment.IsDeleted = true;
            });
        var request = new BookingRequest.Index { Skip = 0, Take = 50 };

        // act
        var result = await CreateAdminService(dbContext).GetIndexAsync(request);

        // assert
        result.Value.Bookings.Single().Status.ShouldBe("Pending");
    }

    [Fact]
    public async Task GetIndexReturnsPendingStatusWhenNoPayment()
    {
        // arrange — seeded booking has no payments
        await using var dbContext = await CreateSeededDbContextAsync(nameof(GetIndexReturnsPendingStatusWhenNoPayment));
        var request = new BookingRequest.Index { Skip = 0, Take = 50 };

        // act
        var result = await CreateAdminService(dbContext).GetIndexAsync(request);

        // assert
        result.Value.Bookings.Single().Status.ShouldBe("Pending");
    }

    [Fact]
    public async Task GetIndexRespectsPagination()
    {
        // arrange — add a second booking
        await using var dbContext = await CreateSeededDbContextAsync(nameof(GetIndexRespectsPagination));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        await CreateService(dbContext).CreateAsync(Request(20, 22, "marie@example.com", single));

        // act — take only 1
        var request = new BookingRequest.Index { Skip = 0, Take = 1 };
        var result = await CreateAdminService(dbContext).GetIndexAsync(request);

        // assert
        result.Value.TotalCount.ShouldBe(2);
        result.Value.Bookings.Count().ShouldBe(1);
    }

    [Fact]
    public async Task GetIndexIncludesRoomNumbers()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(GetIndexIncludesRoomNumbers));
        var request = new BookingRequest.Index { Skip = 0, Take = 50 };

        // act
        var result = await CreateAdminService(dbContext).GetIndexAsync(request);

        // assert — seeded booking has the double room (102)
        result.Value.Bookings.Single().RoomNumbers.ShouldContain("102");
    }

    [Fact]
    public async Task GetIndexReturnsTotalAmountForAllNights()
    {
        // arrange — seeded booking: double room at 109 per night, 10 → 12 Oct = 2 nights
        await using var dbContext = await CreateSeededDbContextAsync(nameof(GetIndexReturnsTotalAmountForAllNights));
        var request = new BookingRequest.Index { Skip = 0, Take = 50 };

        // act
        var result = await CreateAdminService(dbContext).GetIndexAsync(request);

        // assert
        result.Value.Bookings.Single().TotalAmount.ShouldBe(218m);
    }

    // the seeded booking is cancelled, a second booking stays open
    private static async Task<ApplicationDbContext> CreateCancelledAndOpenBookingAsync(string databaseName)
    {
        var dbContext = await CreateSeededDbContextAsync(databaseName,
            booking => CancelAll(booking, "Guest asked to cancel by phone"));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        await CreateService(dbContext).CreateAsync(Request(20, 22, "marie@example.com", single));
        return dbContext;
    }

    [Fact]
    public async Task ReturnOnlyCancelledBookings()
    {
        // arrange
        await using var dbContext = await CreateCancelledAndOpenBookingAsync(nameof(ReturnOnlyCancelledBookings));
        var request = new BookingRequest.Index { Skip = 0, Take = 50, Status = BookingStatusFilters.Cancelled };

        // act
        var result = await CreateAdminService(dbContext).GetIndexAsync(request);

        // assert
        result.Value.Bookings.Single().Status.ShouldBe("Cancelled");
    }

    [Fact]
    public async Task ExcludeCancelledBookingsWhenFilteringNotCancelled()
    {
        // arrange
        await using var dbContext = await CreateCancelledAndOpenBookingAsync(nameof(ExcludeCancelledBookingsWhenFilteringNotCancelled));
        var request = new BookingRequest.Index { Skip = 0, Take = 50, Status = BookingStatusFilters.NotCancelled };

        // act
        var result = await CreateAdminService(dbContext).GetIndexAsync(request);

        // assert
        result.Value.Bookings.Single().Status.ShouldBe("Pending");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(BookingStatusFilters.All)]
    public async Task IncludeCancelledBookingsWithoutFilter(string? filter)
    {
        // arrange
        await using var dbContext = await CreateCancelledAndOpenBookingAsync($"{nameof(IncludeCancelledBookingsWithoutFilter)}-{filter ?? "null"}");
        var request = new BookingRequest.Index { Skip = 0, Take = 50, Status = filter };

        // act
        var result = await CreateAdminService(dbContext).GetIndexAsync(request);

        // assert
        result.Value.TotalCount.ShouldBe(2);
        result.Value.Bookings.Select(x => x.Status).ShouldBe(["Pending", "Cancelled"], ignoreOrder: true);
    }

    [Theory]
    [InlineData(BookingStatusFilters.Cancelled)]
    [InlineData(BookingStatusFilters.NotCancelled)]
    public async Task CountOnlyFilteredBookings(string filter)
    {
        // arrange
        await using var dbContext = await CreateCancelledAndOpenBookingAsync($"{nameof(CountOnlyFilteredBookings)}-{filter}");
        var request = new BookingRequest.Index { Skip = 0, Take = 50, Status = filter };

        // act
        var result = await CreateAdminService(dbContext).GetIndexAsync(request);

        // assert
        result.Value.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task IgnoreDeletedBookingsWhenFilteringOnlyCancelled()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(
            nameof(IgnoreDeletedBookingsWhenFilteringOnlyCancelled),
            booking =>
            {
                CancelAll(booking, "Guest asked to cancel by phone");
                booking.IsDeleted = true;
            });
        var request = new BookingRequest.Index { Skip = 0, Take = 50, Status = BookingStatusFilters.Cancelled };

        // act
        var result = await CreateAdminService(dbContext).GetIndexAsync(request);

        // assert
        result.Value.TotalCount.ShouldBe(0);
        result.Value.Bookings.ShouldBeEmpty();
    }

    // changes the min nb of nights of a rate after the seed
    private static async Task SetMinNightsAsync(ApplicationDbContext dbContext, int rateId, int minNights)
    {
        var rate = await dbContext.Rates.SingleAsync(x => x.Id == rateId);
        rate.MinNights = minNights;
        await dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// the server refuses a stay shorter than the min nights of the rate, even if the search was bypassed
    /// </summary>
    [Fact]
    public async Task RejectAStayShorterThanTheMinNights()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(RejectAStayShorterThanTheMinNights));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        await SetMinNightsAsync(dbContext, single.RateId, 5);

        // act, oct 20 to 22 is 2 nights
        var result = await CreateService(dbContext).CreateAsync(Request(20, 22, "marie@example.com", single));

        // assert, nothing saved
        result.Status.ShouldBe(ResultStatus.Invalid);
        (await dbContext.Bookings.CountAsync()).ShouldBe(1);
    }

    /// <summary>
    /// a stay of exactly the min nb of nights can be booked
    /// </summary>
    [Fact]
    public async Task AcceptAStayOfExactlyTheMinNights()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(AcceptAStayOfExactlyTheMinNights));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        await SetMinNightsAsync(dbContext, single.RateId, 2);

        // act, 2 nights
        var result = await CreateService(dbContext).CreateAsync(Request(20, 22, "marie@example.com", single));

        // assert
        result.Status.ShouldBe(ResultStatus.Created);
    }

    [Fact]
    public async Task RejectABookingOutsideTheSelectedRatesDateRange()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(RejectABookingOutsideTheSelectedRatesDateRange));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var rate = await dbContext.Rates.SingleAsync(rate => rate.Id == single.RateId);
        rate.StartDate = new DateOnly(2026, 10, 21);
        rate.EndDate = new DateOnly(2026, 10, 31);

        var result = await CreateService(dbContext).CreateAsync(Request(20, 22, "marie@example.com", single));

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldContain(error => error.ErrorMessage.Contains("not available"));
        (await dbContext.Bookings.CountAsync()).ShouldBe(1);

        rate.StartDate = new DateOnly(2026, 10, 20);
        rate.EndDate = new DateOnly(2026, 10, 21);
        var validBoundaryBooking = await CreateService(dbContext).CreateAsync(
            Request(20, 22, "marie@example.com", single));
        validBoundaryBooking.Status.ShouldBe(ResultStatus.Created);
    }

    /// <summary>
    /// the admin detail holds the guest, the stay, the rooms with their rate and the payments
    /// </summary>
    [Fact]
    public async Task ReturnAdminDetailWithGuestStayRoomsAndPayments()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnAdminDetailWithGuestStayRoomsAndPayments), booking =>
        {
            booking.AddPayment(218m, "cs_test_1").MarkAsPaid(new DateTime(2026, 10, 1, 10, 0, 0, DateTimeKind.Utc), "in_1", "INV-1");
        });
        var bookingId = (await dbContext.Bookings.SingleAsync()).Id;

        // act
        var result = await CreateAdminService(dbContext).GetDetailAsync(bookingId);

        // assert
        result.Status.ShouldBe(ResultStatus.Ok);
        var detail = result.Value;
        detail.BookingNumber.ShouldBe("20261001-SVM-000001");
        detail.Status.ShouldBe("Paid");
        detail.CheckIn.ShouldBe(new DateOnly(2026, 10, 10));
        detail.CheckOut.ShouldBe(new DateOnly(2026, 10, 12));

        detail.Guest.Name.ShouldBe("Jan Janssens");
        detail.Guest.Email.ShouldBe(ExistingEmail);
        detail.Guest.Phone.ShouldBe("+32 470 12 34 56");
        detail.Guest.AddressLine1.ShouldBe("Koningstraat 12");
        detail.Guest.AddressLine2.ShouldBeNull();
        detail.Guest.Country.ShouldBe("Belgium");

        var room = detail.Rooms.ShouldHaveSingleItem();
        room.RoomNumber.ShouldBe("102");
        room.RoomName.ShouldBe("Double Room");
        room.RateName.ShouldBe("Non-refundable");

        var payment = detail.Payments.ShouldHaveSingleItem();
        payment.Amount.ShouldBe(218m);
        payment.InvoiceNumber.ShouldBe("INV-1");
    }

    /// <summary>
    /// 2 nights at 109 a night gives 218
    /// </summary>
    [Fact]
    public async Task CalculateNightsAndTotalsOfTheAdminDetail()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(CalculateNightsAndTotalsOfTheAdminDetail));
        var bookingId = (await dbContext.Bookings.SingleAsync()).Id;

        // act
        var result = await CreateAdminService(dbContext).GetDetailAsync(bookingId);

        // assert
        result.Value.Nights.ShouldBe(2);
        result.Value.Rooms.Single().PricePerNight.ShouldBe(109m);
        result.Value.Rooms.Single().Total.ShouldBe(218m);
        result.Value.TotalAmount.ShouldBe(218m);
        result.Value.Status.ShouldBe("Pending");
        result.Value.Payments.ShouldBeEmpty();
    }

    /// <summary>
    /// the popup summary holds only the stay, the guest contact and the room numbers
    /// </summary>
    [Fact]
    public async Task ReturnTheSummaryOfABookingForThePopup()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnTheSummaryOfABookingForThePopup), booking =>
        {
            booking.AddPayment(218m, "cs_test_1").MarkAsPaid(new DateTime(2026, 10, 1, 10, 0, 0, DateTimeKind.Utc), "in_1", "INV-1");
        });
        var bookingId = (await dbContext.Bookings.SingleAsync()).Id;

        // act
        var result = await CreateAdminService(dbContext).GetSummaryAsync(bookingId);

        // assert
        result.Status.ShouldBe(ResultStatus.Ok);
        var summary = result.Value;
        summary.BookingNumber.ShouldBe("20261001-SVM-000001");
        summary.Status.ShouldBe("Paid");
        summary.CheckIn.ShouldBe(new DateOnly(2026, 10, 10));
        summary.CheckOut.ShouldBe(new DateOnly(2026, 10, 12));
        summary.Nights.ShouldBe(2);
        summary.GuestName.ShouldBe("Jan Janssens");
        summary.GuestEmail.ShouldBe(ExistingEmail);
        summary.GuestPhone.ShouldBe("+32 470 12 34 56");
        summary.RoomNumbers.ShouldBe(["102"]);
    }

    [Fact]
    public async Task ReturnNotFoundForTheSummaryOfAnUnknownBooking()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnNotFoundForTheSummaryOfAnUnknownBooking));

        // act
        var result = await CreateAdminService(dbContext).GetSummaryAsync(9999);

        // assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnNotFoundForAnUnknownBooking()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnNotFoundForAnUnknownBooking));

        // act
        var result = await CreateAdminService(dbContext).GetDetailAsync(9999);

        // assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnNotFoundForADeletedBooking()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(
            nameof(ReturnNotFoundForADeletedBooking), booking => booking.IsDeleted = true);
        var bookingId = (await dbContext.Bookings.SingleAsync()).Id;

        // act
        var result = await CreateAdminService(dbContext).GetDetailAsync(bookingId);

        // assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    // ── GetMatrixAsync ─────────────────────────────────────────────────────────

    [Fact]
    public async Task GetMatrixReturnsCorrectCellStatusForPaidAndPendingBookings()
    {
        // arrange — seeded booking (Double Room, Oct 10-12) has no payments → Temporary.
        // Add a second booking (Single Room, Oct 10-12) that is paid → Occupied.
        await using var dbContext = await CreateSeededDbContextAsync(nameof(GetMatrixReturnsCorrectCellStatusForPaidAndPendingBookings));
        var single = await dbContext.Rooms.Include(x => x.RoomType).ThenInclude(x => x.Rates).ThenInclude(x => x.RefundPolicy).SingleAsync(x => x.RoomType.Name == "Single Room");
        var guest = await dbContext.Guests.FirstAsync();
        var paidBooking = new Booking("20261001-SVM-000002", guest, new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 12), 2);
        paidBooking.AddRoom(single, single.RoomType.Rates.First());
        var payment = paidBooking.AddPayment(158m);
        payment.MarkAsPaid(DateTime.UtcNow);
        dbContext.Bookings.Add(paidBooking);
        await dbContext.SaveChangesAsync();

        var request = new BookingRequest.Matrix
        {
            WindowStart = new DateOnly(2026, 10, 9),
            WindowDays = 7,
        };

        // act
        var result = await CreateAdminService(dbContext).GetMatrixAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Ok);
        var matrix = result.Value;
        matrix.Rows.Count.ShouldBe(2);

        // Double Room had only a pending (unpaid) booking → status must be Temporary
        var doubleRow = matrix.Rows.Single(r => r.RoomName == "Double Room");
        doubleRow.Bookings.Count.ShouldBe(1);
        doubleRow.Bookings[0].Status.ShouldBe(CellStatus.Temporary);

        // Single Room had a paid booking → status must be Occupied
        var singleRow = matrix.Rows.Single(r => r.RoomName == "Single Room");
        singleRow.Bookings.Count.ShouldBe(1);
        singleRow.Bookings[0].BookingNumber.ShouldBe("20261001-SVM-000002");
        singleRow.Bookings[0].Status.ShouldBe(CellStatus.Occupied);
    }

    [Fact]
    public async Task GetMatrixReturnsAllRoomsAndIncludesTemporaryBookings()
    {
        // arrange — db has rooms; the seeded booking (Double Room, Oct 10-12) is unpaid → Temporary.
        // The Single Room has no bookings in this window.
        await using var dbContext = await CreateSeededDbContextAsync(nameof(GetMatrixReturnsAllRoomsAndIncludesTemporaryBookings));
        var request = new BookingRequest.Matrix
        {
            WindowStart = new DateOnly(2026, 10, 9),
            WindowDays = 7,
        };

        // act
        var result = await CreateAdminService(dbContext).GetMatrixAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.Rows.Count.ShouldBe(2);

        // Single Room — no bookings in this window at all
        var singleRow = result.Value.Rows.Single(r => r.RoomName == "Single Room");
        singleRow.Bookings.Count.ShouldBe(0);

        // Double Room — one Temporary booking (the seeded unpaid booking)
        var doubleRow = result.Value.Rows.Single(r => r.RoomName == "Double Room");
        doubleRow.Bookings.Count.ShouldBe(1);
        doubleRow.Bookings[0].Status.ShouldBe(CellStatus.Temporary);
    }

    // ── CancelAsync ────────────────────────────────────────────────────────────

    private static void Pay(Booking booking, decimal amount = 218m)
        => booking.AddPayment(amount).MarkAsPaid(new DateTime(2026, 10, 1, 10, 0, 0, DateTimeKind.Utc));

    // for a booking that doesn't exist, so without rooms
    private static BookingRequest.Cancel CancelRequest(int bookingId) => new()
    {
        BookingId = bookingId,
        Reason = "Guest asked to cancel by phone",
    };

    // cancels the only room of the booking, the other cancellation tests are in BookingServiceCancelRoomsShould
    private static async Task<BookingRequest.Cancel> CancelRequestAsync(ApplicationDbContext dbContext, int bookingId, decimal refund = 0m)
    {
        var booking = await dbContext.Bookings.Include(x => x.Rooms).SingleAsync(x => x.Id == bookingId);
        var request = CancelRequest(bookingId);
        request.Rooms = [new BookingRequest.Cancel.RoomSelection { BookingRoomId = booking.Rooms.Single().Id, RefundAmount = refund }];
        return request;
    }

    // cancels all rooms, the refund goes on the 1st one
    private static void CancelAll(Booking booking, string reason, decimal refund = 0m)
        => booking.CancelRooms(
            booking.Rooms.Select((x, i) => new RoomCancellation(x, i == 0 ? refund : 0m)).ToList(),
            DateTime.UtcNow,
            reason);

    /// <summary>
    /// adds a paid booking of the single room (79 a night, refundable) for 2 nights, starting in the given nb of days
    /// </summary>
    private static async Task<int> AddFutureBookingAsync(ApplicationDbContext dbContext, int daysUntilCheckIn, decimal paid = 158m, Action<Rate>? rateAtBookingTime = null)
    {
        var single = await dbContext.Rooms.Include(x => x.RoomType).ThenInclude(x => x.Rates).ThenInclude(x => x.RefundPolicy).SingleAsync(x => x.RoomType.Name == "Single Room");
        var guest = await dbContext.Guests.FirstAsync();
        var checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(daysUntilCheckIn);
        var booking = new Booking("20261001-SVM-000003", guest, checkIn, checkIn.AddDays(2), 1);
        var rate = single.RoomType.Rates.Single(x => x.Name == "Standard");
        rateAtBookingTime?.Invoke(rate);
        booking.AddRoom(single, rate);
        Pay(booking, paid);
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync();
        return booking.Id;
    }

    [Fact]
    public async Task CancelABookingAndRecordTheRefund()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(CancelABookingAndRecordTheRefund), booking => Pay(booking));
        var bookingId = (await dbContext.Bookings.SingleAsync()).Id;

        // act
        var result = await CreateAdminService(dbContext).CancelAsync(await CancelRequestAsync(dbContext, bookingId, 100m));

        // assert
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.BookingNumber.ShouldBe("20261001-SVM-000001");
        result.Value.RefundAmount.ShouldBe(100m);
        result.Value.CancelledRoomCount.ShouldBe(1);
        result.Value.RemainingRoomCount.ShouldBe(0);
        var booking = await dbContext.Bookings.Include(x => x.Rooms).SingleAsync();
        booking.IsCancelled.ShouldBeTrue();
        booking.Rooms.Single().CancellationReason.ShouldBe("Guest asked to cancel by phone");
        booking.Rooms.Single().RefundAmount.ShouldBe(100m);
    }

    [Fact]
    public async Task NotTouchStripeWhenCancelling()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(NotTouchStripeWhenCancelling), booking => Pay(booking));
        var bookingId = (await dbContext.Bookings.SingleAsync()).Id;

        // act
        var result = await CreateAdminService(dbContext).CancelAsync(await CancelRequestAsync(dbContext, bookingId, 218m));

        // assert, the refund is only recorded, the admin pays it back by hand
        result.IsSuccess.ShouldBeTrue();
        typeof(BookingAdminService).GetConstructors()
            .SelectMany(c => c.GetParameters())
            .ShouldNotContain(p => p.ParameterType == typeof(IStripePaymentGateway));
    }

    [Fact]
    public async Task KeepACancelledBookingVisibleWithItsTerms()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(KeepACancelledBookingVisibleWithItsTerms), booking => Pay(booking));
        var bookingId = (await dbContext.Bookings.SingleAsync()).Id;
        var service = CreateAdminService(dbContext);
        await service.CancelAsync(await CancelRequestAsync(dbContext, bookingId, 50m));

        // act
        var detail = await service.GetDetailAsync(bookingId);
        var index = await service.GetIndexAsync(new BookingRequest.Index { Skip = 0, Take = 50 });

        // assert
        detail.Status.ShouldBe(ResultStatus.Ok);
        detail.Value.Status.ShouldBe("Cancelled");
        detail.Value.TotalAmount.ShouldBe(218m);
        detail.Value.Rooms.Single().PricePerNight.ShouldBe(109m);
        detail.Value.Payments.Single().Amount.ShouldBe(218m);
        var cancellation = detail.Value.Rooms.Single().Cancellation;
        cancellation.ShouldNotBeNull();
        cancellation.Reason.ShouldBe("Guest asked to cancel by phone");
        cancellation.RefundAmount.ShouldBe(50m);
        detail.Value.ActiveAmount.ShouldBe(0m);
        detail.Value.RefundedAmount.ShouldBe(50m);
        index.Value.Bookings.Single().Status.ShouldBe("Cancelled");
    }

    [Fact]
    public async Task ReturnConflictWhenAlreadyCancelled()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnConflictWhenAlreadyCancelled), booking =>
        {
            Pay(booking);
            CancelAll(booking, "First reason", 10m);
        });
        var bookingId = (await dbContext.Bookings.SingleAsync()).Id;

        // act
        var result = await CreateAdminService(dbContext).CancelAsync(await CancelRequestAsync(dbContext, bookingId, 20m));

        // assert, the 1st cancellation is kept
        result.Status.ShouldBe(ResultStatus.Conflict);
        var booking = await dbContext.Bookings.Include(x => x.Rooms).SingleAsync();
        booking.Rooms.Single().CancellationReason.ShouldBe("First reason");
        booking.Rooms.Single().RefundAmount.ShouldBe(10m);
    }

    [Fact]
    public async Task RejectARefundAboveTheAmountPaid()
    {
        // arrange, 100 of the 218 paid
        await using var dbContext = await CreateSeededDbContextAsync(nameof(RejectARefundAboveTheAmountPaid), booking => Pay(booking, 100m));
        var bookingId = (await dbContext.Bookings.SingleAsync()).Id;

        // act
        var result = await CreateAdminService(dbContext).CancelAsync(await CancelRequestAsync(dbContext, bookingId, 100.01m));

        // assert, nothing saved
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.Single().ErrorMessage.ShouldContain("100.00");
        (await dbContext.Bookings.Include(x => x.Rooms).SingleAsync()).IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public async Task RejectARefundForAnUnpaidBooking()
    {
        // arrange, nothing paid
        await using var dbContext = await CreateSeededDbContextAsync(nameof(RejectARefundForAnUnpaidBooking));
        var bookingId = (await dbContext.Bookings.SingleAsync()).Id;

        // act
        var result = await CreateAdminService(dbContext).CancelAsync(await CancelRequestAsync(dbContext, bookingId, 1m));

        // assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        (await dbContext.Bookings.Include(x => x.Rooms).SingleAsync()).IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public async Task CancelAnUnpaidBookingWithoutRefund()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(CancelAnUnpaidBookingWithoutRefund));
        var bookingId = (await dbContext.Bookings.SingleAsync()).Id;

        // act
        var result = await CreateAdminService(dbContext).CancelAsync(await CancelRequestAsync(dbContext, bookingId));

        // assert
        result.Status.ShouldBe(ResultStatus.Ok);
        (await dbContext.Bookings.Include(x => x.Rooms).SingleAsync()).IsCancelled.ShouldBeTrue();
    }

    [Fact]
    public async Task ReturnNotFoundWhenCancellingAnUnknownBooking()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnNotFoundWhenCancellingAnUnknownBooking));

        // act
        var result = await CreateAdminService(dbContext).CancelAsync(CancelRequest(9999));

        // assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnNotFoundWhenCancellingADeletedBooking()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(
            nameof(ReturnNotFoundWhenCancellingADeletedBooking), booking => booking.IsDeleted = true);
        var bookingId = (await dbContext.Bookings.SingleAsync()).Id;

        // act
        var result = await CreateAdminService(dbContext).CancelAsync(await CancelRequestAsync(dbContext, bookingId));

        // assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task FreeTheRoomsOfACancelledBooking()
    {
        // arrange, the double room is booked from oct 10 to 12, then cancelled
        await using var dbContext = await CreateSeededDbContextAsync(nameof(FreeTheRoomsOfACancelledBooking),
            booking => CancelAll(booking, "Guest is ill"));
        var doubleRoom = await RoomAndRateAsync(dbContext, "Double Room", "Fully refundable");

        // act
        var result = await CreateService(dbContext).CreateAsync(Request(10, 12, "marie@example.com", doubleRoom));

        // assert
        result.Status.ShouldBe(ResultStatus.Created);
    }

    [Fact]
    public async Task HideCancelledBookingsFromTheMatrix()
    {
        // arrange, a paid booking that is cancelled
        await using var dbContext = await CreateSeededDbContextAsync(nameof(HideCancelledBookingsFromTheMatrix), booking =>
        {
            Pay(booking);
            CancelAll(booking, "Guest is ill");
        });

        // act
        var result = await CreateAdminService(dbContext).GetMatrixAsync(new BookingRequest.Matrix
        {
            WindowStart = new DateOnly(2026, 10, 9),
            WindowDays = 7,
        });

        // assert
        result.Value.Rows.ShouldAllBe(r => r.Bookings.Count == 0);
    }

    [Fact]
    public async Task RefuseACheckoutSessionForACancelledBooking()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(RefuseACheckoutSessionForACancelledBooking),
            booking => CancelAll(booking, "Guest is ill"));
        var bookingId = (await dbContext.Bookings.SingleAsync()).Id;

        // act
        var result = await CreateService(dbContext).CreateCheckoutSessionAsync(
            new BookingRequest.CreateCheckoutSession { BookingId = bookingId });

        // assert
        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    /// <summary>
    /// the refundable rate gives 100 pct from 30 days before arrival, 50 pct from 7 days, nothing after
    /// </summary>
    [Theory]
    [InlineData(60, 158)]
    [InlineData(10, 79)]
    [InlineData(2, 0)]
    public async Task SuggestTheRefundOfTheCancellationPolicy(int daysUntilCheckIn, decimal expected)
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync($"{nameof(SuggestTheRefundOfTheCancellationPolicy)}-{daysUntilCheckIn}");
        var bookingId = await AddFutureBookingAsync(dbContext, daysUntilCheckIn);

        // act
        var result = await CreateAdminService(dbContext).GetDetailAsync(bookingId);

        // assert
        result.Value.PaidAmount.ShouldBe(158m);
        result.Value.Rooms.Single().RefundAmount.ShouldBe(expected);
    }

    [Fact]
    public async Task LimitWhatCanBeRefundedToTheAmountPaid()
    {
        // arrange, only 100 of the 158 paid
        await using var dbContext = await CreateSeededDbContextAsync(nameof(LimitWhatCanBeRefundedToTheAmountPaid));
        var bookingId = await AddFutureBookingAsync(dbContext, 60, paid: 100m);

        // act
        var result = await CreateAdminService(dbContext).GetDetailAsync(bookingId);

        // assert
        result.Value.RefundableAmount.ShouldBe(100m);
    }

    [Fact]
    public async Task SaveTheNbOfGuests()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(SaveTheNbOfGuests));
        var doubleRoom = await RoomAndRateAsync(dbContext, "Double Room", "Fully refundable");
        var request = Request(20, 22, "marie@example.com", doubleRoom);
        request.Adults = 2;

        // act
        var result = await CreateService(dbContext).CreateAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Created);
        var booking = await dbContext.Bookings.SingleAsync(x => x.Id == result.Value.BookingId);
        booking.Adults.ShouldBe(2);
    }

    /// <summary>
    /// the single room fits 1 guest, the search hides it for 2 guests but the api can be called directly
    /// </summary>
    [Fact]
    public async Task RejectMoreGuestsThanTheRoomsFit()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(RejectMoreGuestsThanTheRoomsFit));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(20, 22, "marie@example.com", single);
        request.Adults = 2;

        // act
        var result = await CreateService(dbContext).CreateAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        (await dbContext.Bookings.CountAsync()).ShouldBe(1);
    }

    /// <summary>
    /// 3 guests fit in the double room plus the single room
    /// </summary>
    [Fact]
    public async Task AcceptGuestsSpreadOverSeveralRooms()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(AcceptGuestsSpreadOverSeveralRooms));
        var doubleRoom = await RoomAndRateAsync(dbContext, "Double Room", "Fully refundable");
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(20, 22, "marie@example.com", doubleRoom, single);
        request.Adults = 3;

        // act
        var result = await CreateService(dbContext).CreateAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Created);
    }

    [Fact]
    public async Task ReturnTheNbOfGuestsInTheAdminDetail()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnTheNbOfGuestsInTheAdminDetail));
        var bookingId = (await dbContext.Bookings.SingleAsync()).Id;

        // act
        var result = await CreateAdminService(dbContext).GetDetailAsync(bookingId);

        // assert
        result.Value.Adults.ShouldBe(2);
    }

    /// <summary>
    /// 100 pct from 30 days before arrival, 50 pct from 7 days, nothing within 7 days, same for the page and the cancel form
    /// </summary>
    [Theory]
    [InlineData(30, 100, 158)]
    [InlineData(29, 50, 79)]
    [InlineData(7, 50, 79)]
    [InlineData(6, 0, 0)]
    public async Task ApplyTheRefundStepsOfTheAgreedPolicy(int daysUntilCheckIn, int expectedPercent, decimal expectedRefund)
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync($"{nameof(ApplyTheRefundStepsOfTheAgreedPolicy)}-{daysUntilCheckIn}");
        var bookingId = await AddFutureBookingAsync(dbContext, daysUntilCheckIn);

        // act
        var result = await CreateAdminService(dbContext).GetDetailAsync(bookingId);

        // assert
        var detail = result.Value;
        var room = detail.Rooms.ShouldHaveSingleItem();
        room.IsRefundable.ShouldBeTrue();
        room.FullRefundUntil.ShouldBe(detail.CheckIn.AddDays(-30));
        room.PartialRefundUntil.ShouldBe(detail.CheckIn.AddDays(-7));
        room.RefundPercent.ShouldBe(expectedPercent);
        room.RefundAmount.ShouldBe(expectedRefund);
        room.RefundReferenceDate.ShouldBe(DateOnly.FromDateTime(DateTime.UtcNow));
    }

    [Fact]
    public async Task ShowNoRefundForANonRefundableRate()
    {
        // arrange, far enough ahead for a full refund on a refundable rate
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ShowNoRefundForANonRefundableRate));
        var bookingId = await AddFutureBookingAsync(dbContext, 60,
            rateAtBookingTime: rate => rate.MakeNonRefundable());

        // act
        var result = await CreateAdminService(dbContext).GetDetailAsync(bookingId);

        // assert
        var room = result.Value.Rooms.ShouldHaveSingleItem();
        room.IsRefundable.ShouldBeFalse();
        room.FullRefundUntil.ShouldBeNull();
        room.PartialRefundUntil.ShouldBeNull();
        room.RefundPercent.ShouldBe(0);
        room.RefundAmount.ShouldBe(0m);
    }

    /// <summary>
    /// the admin changes the rate after the guest booked, the booking keeps the name and policy agreed at booking time
    /// </summary>
    [Fact]
    public async Task KeepTheAgreedRateAndPolicyWhenTheRateChangesLater()
    {
        // arrange, 10 days ahead gives 50 pct on the agreed policy
        await using var dbContext = await CreateSeededDbContextAsync(nameof(KeepTheAgreedRateAndPolicyWhenTheRateChangesLater));
        var bookingId = await AddFutureBookingAsync(dbContext, 10);
        var rate = (await dbContext.Rooms.Include(x => x.RoomType).ThenInclude(x => x.Rates).ThenInclude(x => x.RefundPolicy).SingleAsync(x => x.RoomType.Name == "Single Room")).RoomType.Rates.Single(x => x.Name == "Standard");
        rate.Name = "Saver";
        // the shared policy changes and the rate drops it
        rate.RefundPolicy!.Update("Strict", 60, 14, 25);
        rate.MakeNonRefundable();
        await dbContext.SaveChangesAsync();

        // act
        var result = await CreateAdminService(dbContext).GetDetailAsync(bookingId);

        // assert
        var room = result.Value.Rooms.ShouldHaveSingleItem();
        room.RateName.ShouldBe("Standard");
        room.IsRefundable.ShouldBeTrue();
        room.FullRefundDays.ShouldBe(30);
        room.PartialRefundDays.ShouldBe(7);
        room.PartialRefundPercent.ShouldBe(50);
        room.RefundPercent.ShouldBe(50);
        room.RefundAmount.ShouldBe(79m);
    }

    /// <summary>
    /// cancelled 10 days before arrival, the page shows the 50 pct of that day, not the 0 pct of today
    /// </summary>
    [Fact]
    public async Task UseTheCancellationDateForTheRefundOfACancelledBooking()
    {
        // arrange, check-in was 2 days ago so today would give nothing
        await using var dbContext = await CreateSeededDbContextAsync(nameof(UseTheCancellationDateForTheRefundOfACancelledBooking));
        var bookingId = await AddFutureBookingAsync(dbContext, -2);
        var booking = await dbContext.Bookings.Include(x => x.Payments).Include(x => x.Rooms).SingleAsync(x => x.Id == bookingId);
        var cancelledOn = booking.CheckIn.AddDays(-10);
        booking.CancelRooms(
            [new RoomCancellation(booking.Rooms.Single(), 79m)],
            cancelledOn.ToDateTime(new TimeOnly(9, 0), DateTimeKind.Utc),
            "Guest asked to cancel by phone");
        await dbContext.SaveChangesAsync();

        // act
        var result = await CreateAdminService(dbContext).GetDetailAsync(bookingId);

        // assert
        result.Status.ShouldBe(ResultStatus.Ok);
        var room = result.Value.Rooms.ShouldHaveSingleItem();
        room.RefundReferenceDate.ShouldBe(cancelledOn);
        room.RefundPercent.ShouldBe(50);
        room.RefundAmount.ShouldBe(79m);
    }

    [Fact]
    public async Task BookingCreate_ReturnsConflict_WhenRoomIsClosed()
    {
        // arrange: close single room from Oct 15 to Oct 20
        await using var dbContext = await CreateSeededDbContextAsync(nameof(BookingCreate_ReturnsConflict_WhenRoomIsClosed));
        var singleRoom = await dbContext.Rooms.SingleAsync(r => r.RoomType.Name == "Single Room");
        singleRoom.AddClosure(new DateOnly(2026, 10, 15), new DateOnly(2026, 10, 20), "Closed for maintenance");
        await dbContext.SaveChangesAsync();

        var (roomId, rateId) = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(16, 18, "guest@example.com", (roomId, rateId));

        // act
        var result = await CreateService(dbContext).CreateAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.ShouldContain(e => e.Contains("Single Room is not available for these dates"));
    }

    [Fact]
    public async Task BookingCreate_Succeeds_WhenStayEndsOnSameDayClosureBegins()
    {
        // arrange: closure starts on Oct 18; guest checks in Oct 15 and checks out Oct 18
        await using var dbContext = await CreateSeededDbContextAsync(nameof(BookingCreate_Succeeds_WhenStayEndsOnSameDayClosureBegins));
        var singleRoom = await dbContext.Rooms.SingleAsync(r => r.RoomType.Name == "Single Room");
        singleRoom.AddClosure(new DateOnly(2026, 10, 18), new DateOnly(2026, 10, 20), "Closed for maintenance");
        await dbContext.SaveChangesAsync();

        var (roomId, rateId) = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(15, 18, "guest@example.com", (roomId, rateId));

        // act
        var result = await CreateService(dbContext).CreateAsync(request);

        // assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task SaveAndReturnTheSourceOfAManualBooking()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(SaveAndReturnTheSourceOfAManualBooking));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(20, 23, "marie@example.com", single);
        request.Source = "  Phone  ";
        request.PaymentOption = BookingPaymentOptions.PayOnSite;

        // act
        var created = await CreateService(dbContext, session: AdminSession()).CreateAsync(request);
        var detail = await CreateAdminService(dbContext).GetDetailAsync(created.Value.BookingId);

        // assert
        created.Status.ShouldBe(ResultStatus.Created);
        detail.Status.ShouldBe(ResultStatus.Ok);
        detail.Value.Source.ShouldBe("Phone");
        detail.Value.PaymentOption.ShouldBe(BookingPaymentOptions.PayOnSite);
    }

    [Theory]
    [InlineData(BookingPaymentOptions.Stripe, BookingPaymentOption.Stripe)]
    [InlineData(BookingPaymentOptions.PayOnSite, BookingPaymentOption.PayOnSite)]
    [InlineData(BookingPaymentOptions.NoPaymentYet, BookingPaymentOption.NoPaymentYet)]
    public async Task SaveAndReturnPaymentOptionForManualBooking(string paymentOption, BookingPaymentOption expected)
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync($"{nameof(SaveAndReturnPaymentOptionForManualBooking)}_{paymentOption}");
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(20, 23, "marie@example.com", single);
        request.Source = "Phone";
        request.PaymentOption = paymentOption;

        // act
        var created = await CreateService(dbContext, session: AdminSession()).CreateAsync(request);
        var saved = await dbContext.Bookings.SingleAsync(x => x.Id == created.Value.BookingId);
        var detail = await CreateAdminService(dbContext).GetDetailAsync(created.Value.BookingId);

        // assert
        created.Status.ShouldBe(ResultStatus.Created);
        saved.PaymentOption.ShouldBe(expected);
        detail.Status.ShouldBe(ResultStatus.Ok);
        detail.Value.PaymentOption.ShouldBe(paymentOption);
    }

    [Fact]
    public async Task ForbidManualBookingSourceForNonAdminUsers()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ForbidManualBookingSourceForNonAdminUsers));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(20, 23, "marie@example.com", single);
        request.Source = "Phone";

        // act
        var result = await CreateService(dbContext, session: AnonymousSession()).CreateAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Forbidden);
        (await dbContext.Bookings.CountAsync()).ShouldBe(1);
    }

    [Theory]
    [InlineData(BookingPaymentOptions.PayOnSite)]
    [InlineData(BookingPaymentOptions.NoPaymentYet)]
    public async Task ForbidNonStripePaymentOptionForNonAdminUsers(string paymentOption)
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync($"{nameof(ForbidNonStripePaymentOptionForNonAdminUsers)}_{paymentOption}");
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(20, 23, "marie@example.com", single);
        request.Source = null;
        request.PaymentOption = paymentOption;

        // act
        var result = await CreateService(dbContext, session: AnonymousSession()).CreateAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Forbidden);
        (await dbContext.Bookings.CountAsync()).ShouldBe(1);
    }

    [Theory]
    [InlineData(true, ResultStatus.Created)]
    [InlineData(false, ResultStatus.Forbidden)]
    public async Task LetOnlyAnAllowedGuestPayOnSite(bool canPayOnSite, ResultStatus expected)
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync($"{nameof(LetOnlyAnAllowedGuestPayOnSite)}_{canPayOnSite}");
        dbContext.Guests.Single(g => g.Email == ExistingEmail).CanPayOnSite = canPayOnSite;
        await dbContext.SaveChangesAsync();
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(20, 23, ExistingEmail, single);
        request.Source = null;
        request.PaymentOption = BookingPaymentOptions.PayOnSite;

        // act
        var result = await CreateService(dbContext, session: AnonymousSession()).CreateAsync(request);

        // assert
        result.Status.ShouldBe(expected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmAPayOnSiteBookingOnlyWithItsTokenAndEmail(bool adminLoggedIn)
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync($"{nameof(ConfirmAPayOnSiteBookingOnlyWithItsTokenAndEmail)}_{adminLoggedIn}");
        dbContext.Guests.Single(g => g.Email == ExistingEmail).CanPayOnSite = true;
        await dbContext.SaveChangesAsync();
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(20, 23, ExistingEmail, single);
        request.Source = null;
        request.PaymentOption = BookingPaymentOptions.PayOnSite;
        var emailService = Substitute.For<IEmailService>();
        var service = new BookingService(dbContext, Substitute.For<IStripePaymentGateway>(), Substitute.For<IConfiguration>(),
            new FakeLanguageProvider("en"), adminLoggedIn ? AdminSession() : AnonymousSession(),
            confirmationMailer: new BookingConfirmationMailer(emailService, Substitute.For<IConfiguration>()));
        var token = (await service.CreateAsync(request)).Value.AccessToken!;

        // the guest gets the confirmation right away, no Stripe webhook will send it
        await emailService.Received(1).SendBookingConfirmationAsync(
            Arg.Is<BookingConfirmationEmail>(x => x.GuestEmail == ExistingEmail && x.IsPayOnSite), Arg.Any<CancellationToken>());

        // act
        var confirmed = await service.GetConfirmationAsync(new BookingRequest.GuestDetail { Token = token, Email = ExistingEmail });
        var wrongEmail = await service.GetConfirmationAsync(new BookingRequest.GuestDetail { Token = token, Email = "someone.else@example.com" });

        // assert
        confirmed.Value.IsPayOnSite.ShouldBeTrue();
        wrongEmail.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task CreateBookingWithValidPromotionCodeAndDeductFromTotal()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(CreateBookingWithValidPromotionCodeAndDeductFromTotal));
        var today = EstateClock.Today();
        var promo = new PromotionCode(
            "OCTOBER10",
            PromotionDiscountType.Percentage,
            10m,
            today.AddDays(-5),
            today.AddDays(30),
            null,
            PromotionAppliesTo.AllRates);
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var (roomId, rateId) = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        // 3 nights x 79 EUR = 237 EUR. 10% discount = 23.70 EUR. Total after discount = 213.30 EUR.
        var request = Request(15, 18, "guest@example.com", (roomId, rateId));
        request.PromotionCode = "OCTOBER10";

        var result = await CreateService(dbContext).CreateAsync(request);

        result.IsSuccess.ShouldBeTrue();
        result.Value.TotalAmount.ShouldBe(213.30m);

        var booking = await dbContext.Bookings.SingleAsync(b => b.Id == result.Value.BookingId);
        booking.AppliedPromotionCode.ShouldBe("OCTOBER10");
        booking.PromotionDiscount.ShouldBe(23.70m);
        booking.AmountDue.ShouldBe(213.30m);
    }

    [Fact]
    public async Task ReturnNotFoundWhenBookingWithNonExistentPromotionCode()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnNotFoundWhenBookingWithNonExistentPromotionCode));
        var (roomId, rateId) = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(15, 18, "guest@example.com", (roomId, rateId));
        request.PromotionCode = "DOESNOTEXIST";

        var result = await CreateService(dbContext).CreateAsync(request);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task FindTheBookingOfTheGuestByAccessTokenAndEmail()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(FindTheBookingOfTheGuestByAccessTokenAndEmail));
        var token = dbContext.Bookings.Single().AccessToken;

        // act, token copied by hand in upper case, email typed in other case and with spaces like a guest might
        var result = await CreateService(dbContext).GetGuestDetailAsync(new BookingRequest.GuestDetail
        {
            Token = token.ToUpperInvariant(),
            Email = " Jan.Janssens@Example.com ",
        });

        // assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.BookingNumber.ShouldBe("20261001-SVM-000001");
        result.Value.Adults.ShouldBe(2);
        result.Value.Rooms.ShouldHaveSingleItem().RoomName.ShouldBe("Double Room");
        result.Value.Rooms[0].Total.ShouldBe(218m);
        result.Value.Status.ShouldBe(BookingStatus.Pending);
    }

    [Fact]
    public async Task NotShowABookingForAnUnknownAccessToken()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(NotShowABookingForAnUnknownAccessToken));

        // act
        var result = await CreateService(dbContext).GetGuestDetailAsync(new BookingRequest.GuestDetail
        {
            Token = "0123456789abcdef0123456789abcdef",
            Email = ExistingEmail,
        });

        // assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnInvalidWhenBookingWithInactivePromotionCode()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ReturnInvalidWhenBookingWithInactivePromotionCode));
        var today = EstateClock.Today();
        var promo = new PromotionCode(
            "INACTIVE",
            PromotionDiscountType.Fixed,
            20m,
            today.AddDays(-5),
            today.AddDays(30),
            null,
            PromotionAppliesTo.AllRates,
            isActive: false);
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var (roomId, rateId) = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(15, 18, "guest@example.com", (roomId, rateId));
        request.PromotionCode = "INACTIVE";

        var result = await CreateService(dbContext).CreateAsync(request);

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldContain(e => e.ErrorMessage.Contains("not active"));
    }

    [Fact]
    public async Task NotShowTheBookingForAnotherEmail()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(NotShowTheBookingForAnotherEmail));
        var token = dbContext.Bookings.Single().AccessToken;

        // act
        var result = await CreateService(dbContext).GetGuestDetailAsync(new BookingRequest.GuestDetail
        {
            Token = token,
            Email = "someone.else@example.com",
        });

        // assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task OverrideCalculatedNetPriceForAdminWithoutVat()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(OverrideCalculatedNetPriceForAdminWithoutVat));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(20, 23, "marie@example.com", single);
        request.Rooms[0].CustomNetPricePerNight = 65m;

        // act
        var result = await CreateService(dbContext, session: AdminSession()).CreateAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Created);
        result.Value.TotalAmount.ShouldBe(195m);
        var bookingRoom = await dbContext.BookingRooms.Include(x => x.Rate)
            .SingleAsync(x => x.Booking.Id == result.Value.BookingId);
        bookingRoom.PricePerNight.ShouldBe(65m);
        bookingRoom.Rate.PricePerNight.ShouldBe(79m);
        bookingRoom.VatPercentage.ShouldBe(0m);
    }

    [Fact]
    public async Task OverrideCalculatedNetPriceForAdminAndRecalculateVat()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(OverrideCalculatedNetPriceForAdminAndRecalculateVat));
        var settings = await dbContext.GeneralSettings.SingleAsync();
        settings.Update(true, 20m);
        await dbContext.SaveChangesAsync();
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(20, 23, "marie@example.com", single);
        request.Rooms[0].CustomNetPricePerNight = 100m;

        // act
        var result = await CreateService(dbContext, session: AdminSession()).CreateAsync(request);

        // assert, 100 net + 20% VAT = 120 / night * 3 nights = 360
        result.Status.ShouldBe(ResultStatus.Created);
        result.Value.TotalAmount.ShouldBe(360m);
        var bookingRoom = await dbContext.BookingRooms.Include(x => x.Rate)
            .SingleAsync(x => x.Booking.Id == result.Value.BookingId);
        bookingRoom.PricePerNight.ShouldBe(120m);
        bookingRoom.Rate.PricePerNight.ShouldBe(79m);
        bookingRoom.VatPercentage.ShouldBe(20m);
    }

    [Fact]
    public async Task ForbidPriceOverrideForNonAdminUsers()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(ForbidPriceOverrideForNonAdminUsers));
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(20, 23, "marie@example.com", single);
        request.Rooms[0].CustomNetPricePerNight = 50m;

        // act
        var result = await CreateService(dbContext, session: AnonymousSession()).CreateAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Forbidden);
        (await dbContext.Bookings.CountAsync()).ShouldBe(1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public async Task RejectNonPositiveCustomNetPrice(decimal customPrice)
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync($"{nameof(RejectNonPositiveCustomNetPrice)}_{customPrice}");
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(20, 23, "marie@example.com", single);
        request.Rooms[0].CustomNetPricePerNight = customPrice;

        // act
        var result = await CreateService(dbContext, session: AdminSession()).CreateAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        (await dbContext.Bookings.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task OverrideCalculatedNetPriceOnManualBookingWithPayOnSiteAndPromotionCode()
    {
        // arrange: 3 nights, custom net price 100 EUR/night + 10% promo = 300 - 30 = 270 EUR
        await using var dbContext = await CreateSeededDbContextAsync(nameof(OverrideCalculatedNetPriceOnManualBookingWithPayOnSiteAndPromotionCode));
        var today = EstateClock.Today();
        dbContext.PromotionCodes.Add(new PromotionCode(
            "MANUAL10",
            PromotionDiscountType.Percentage,
            10m,
            today.AddDays(-5),
            today.AddDays(30),
            null,
            PromotionAppliesTo.AllRates));
        await dbContext.SaveChangesAsync();

        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(20, 23, "marie@example.com", single);
        request.Source = "Phone";
        request.PaymentOption = BookingPaymentOptions.PayOnSite;
        request.PromotionCode = "MANUAL10";
        request.Rooms[0].CustomNetPricePerNight = 100m;

        // act
        var result = await CreateService(dbContext, session: AdminSession()).CreateAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Created);
        result.Value.TotalAmount.ShouldBe(270m);
        var booking = await dbContext.Bookings.Include(x => x.Rooms).SingleAsync(x => x.Id == result.Value.BookingId);
        booking.Source.ShouldBe("Phone");
        booking.PaymentOption.ShouldBe(BookingPaymentOption.PayOnSite);
        booking.PromotionDiscount.ShouldBe(30m);
        booking.AmountDue.ShouldBe(270m);
        booking.Rooms.Single().PricePerNight.ShouldBe(100m);
    }

    [Fact]
    public async Task SaveRemarks()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(SaveRemarks));
        var (roomId, rateId) = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(15, 18, "guest@example.com", (roomId, rateId));
        request.Remarks = "Early check-in requested if possible.";

        var result = await CreateService(dbContext).CreateAsync(request);

        result.IsSuccess.ShouldBeTrue();
        var booking = await dbContext.Bookings.SingleAsync(b => b.Id == result.Value.BookingId);
        booking.Remarks.ShouldBe("Early check-in requested if possible.");
    }

    [Fact]
    public async Task SaveNullWhenNoRemarks()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(SaveNullWhenNoRemarks));
        var (roomId, rateId) = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(15, 18, "guest@example.com", (roomId, rateId));
        request.Remarks = null;

        var result = await CreateService(dbContext).CreateAsync(request);

        result.IsSuccess.ShouldBeTrue();
        var booking = await dbContext.Bookings.SingleAsync(b => b.Id == result.Value.BookingId);
        booking.Remarks.ShouldBeNull();
    }

    [Fact]
    public async Task MapRemarksToAdminDetail()
    {
        await using var dbContext = await CreateSeededDbContextAsync(nameof(MapRemarksToAdminDetail), b =>
        {
            b.SetRemarks("Baby cot needed");
        });
        var existingBooking = await dbContext.Bookings.FirstAsync();

        var result = await CreateAdminService(dbContext).GetDetailAsync(existingBooking.Id);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Remarks.ShouldBe("Baby cot needed");
    }

    private static async Task LimitStaysToAsync(ApplicationDbContext dbContext, int maxBookingNights)
    {
        var settings = await dbContext.GeneralSettings.SingleAsync();
        settings.ChangeMaxBookingNights(maxBookingNights);
        await dbContext.SaveChangesAsync();
    }

    [Fact]
    public async Task RefuseAGuestBookingLongerThanTheMaxBookingLength()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(RefuseAGuestBookingLongerThanTheMaxBookingLength));
        await LimitStaysToAsync(dbContext, 2);
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");

        // act
        var result = await CreateService(dbContext, session: AnonymousSession()).CreateAsync(Request(20, 23, "marie@example.com", single));

        // assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldContain(x => x.ErrorMessage.Contains("2 nights"));
        (await dbContext.Bookings.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task AcceptAGuestBookingOfExactlyTheMaxBookingLength()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(AcceptAGuestBookingOfExactlyTheMaxBookingLength));
        await LimitStaysToAsync(dbContext, 3);
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");

        // act
        var result = await CreateService(dbContext, session: AnonymousSession()).CreateAsync(Request(20, 23, "marie@example.com", single));

        // assert
        result.Status.ShouldBe(ResultStatus.Created);
    }

    [Fact]
    public async Task AllowAManualBookingLongerThanTheMaxBookingLength()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(AllowAManualBookingLongerThanTheMaxBookingLength));
        await LimitStaysToAsync(dbContext, 2);
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = Request(20, 23, "marie@example.com", single);
        request.Source = "Phone";
        request.PaymentOption = BookingPaymentOptions.PayOnSite;

        // act
        var result = await CreateService(dbContext, session: AdminSession()).CreateAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Created);
    }

    private static async Task SetBookingWindowAsync(ApplicationDbContext dbContext, int months)
    {
        var settings = await dbContext.GeneralSettings.SingleAsync();
        settings.ChangeBookingWindowMonths(months);
        await dbContext.SaveChangesAsync();
    }

    // a stay of 2 nights that starts the given nb of months from today
    private static BookingRequest.Create RequestInMonths(int months, (int RoomId, int RateId) room)
    {
        var request = Request(20, 22, "marie@example.com", room);
        request.CheckIn = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(months);
        request.CheckOut = request.CheckIn.AddDays(2);
        return request;
    }

    [Fact]
    public async Task RefuseAGuestBookingBeyondTheBookingWindow()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(RefuseAGuestBookingBeyondTheBookingWindow));
        await SetBookingWindowAsync(dbContext, 1);
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");

        // act
        var result = await CreateService(dbContext, session: AnonymousSession()).CreateAsync(RequestInMonths(2, single));

        // assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldContain(x => x.ErrorMessage.Contains("1 months in advance"));
        (await dbContext.Bookings.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task AcceptAGuestBookingOnTheLastDayOfTheBookingWindow()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(AcceptAGuestBookingOnTheLastDayOfTheBookingWindow));
        await SetBookingWindowAsync(dbContext, 1);
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");

        // act
        var result = await CreateService(dbContext, session: AnonymousSession()).CreateAsync(RequestInMonths(1, single));

        // assert
        result.Status.ShouldBe(ResultStatus.Created);
    }

    [Fact]
    public async Task AllowAManualBookingBeyondTheBookingWindow()
    {
        // arrange
        await using var dbContext = await CreateSeededDbContextAsync(nameof(AllowAManualBookingBeyondTheBookingWindow));
        await SetBookingWindowAsync(dbContext, 1);
        var single = await RoomAndRateAsync(dbContext, "Single Room", "Standard");
        var request = RequestInMonths(2, single);
        request.Source = "Phone";
        request.PaymentOption = BookingPaymentOptions.PayOnSite;

        // act
        var result = await CreateService(dbContext, session: AdminSession()).CreateAsync(request);

        // assert
        result.Status.ShouldBe(ResultStatus.Created);
    }
}
