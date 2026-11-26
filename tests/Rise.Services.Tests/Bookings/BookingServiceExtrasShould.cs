using Rise.Shared.Email;
using Rise.Services.Tests.Fakers;
using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Rise.Domain.ExtraServices;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.Bookings;
using Rise.Services.Payments;
using Rise.Shared.Bookings;
using Rise.Shared.Guests;

namespace Rise.Services.Tests.Bookings;

/// <summary>
/// tests for the extras a guest books with the rooms, see <see cref="BookingService.CreateAsync"/>
/// a double room of 100 a night, 10% VAT in the settings, breakfast 15 per person per night and wine tasting 45 per person once
/// at 10% VAT, an inactive spa and a guided tour of 50 once at 22% VAT
/// </summary>
public class BookingServiceExtrasShould
{
    private sealed record Seed(ApplicationDbContext DbContext, BookingService Service, IStripePaymentGateway Stripe,
        int RoomId, int RateId, int BreakfastId, int WineId, int SpaId, int TourId);

    private static async Task<Seed> SeedAsync(string databaseName)
    {
        var dbContext = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options);
        dbContext.GeneralSettings.Add(new GeneralSettings(true, 10m));

        var room = new Room("102", new RoomType("Double Room"));
        var rate = room.RoomType.AddRate("Non-refundable", 100m);
        var breakfast = new ExtraService("Breakfast", 15m, ChargeCadence.PerNight, isPerPerson: true, vatPercentage: 10m);
        var wine = new ExtraService("Wine tasting", 45m, ChargeCadence.Once, isPerPerson: true, vatPercentage: 10m);
        var spa = new ExtraService("Spa", 30m, ChargeCadence.Once, vatPercentage: 10m);
        spa.Deactivate();
        var tour = new ExtraService("Guided tour", 50m, ChargeCadence.Once, vatPercentage: 22m);

        dbContext.Rooms.Add(room);
        dbContext.ExtraServices.AddRange(breakfast, wine, spa, tour);
        await dbContext.SaveChangesAsync();

        var stripe = Substitute.For<IStripePaymentGateway>();
        stripe.CreateCheckoutSessionAsync(Arg.Any<StripeCheckoutSessionRequest>(), Arg.Any<CancellationToken>())
            .Returns(new StripeCheckoutSession("cs_new", "https://checkout.stripe.com/cs_new"));
        var configuration = Substitute.For<IConfiguration>();
        configuration["Stripe:SuccessUrl"].Returns("https://localhost/success");
        configuration["Stripe:CancelUrl"].Returns("https://localhost/cancel");

        return new Seed(dbContext, new BookingService(dbContext, stripe, configuration, new FakeLanguageProvider(), Substitute.For<IEmailService>()), stripe,
            room.Id, rate.Id, breakfast.Id, wine.Id, spa.Id, tour.Id);
    }

    // 3 nights for 2 guests in the double room with the given extras
    private static BookingRequest.Create Request(Seed seed, params (int ExtraServiceId, int Quantity)[] extras) => new()
    {
        CheckIn = new DateOnly(2026, 12, 14),
        CheckOut = new DateOnly(2026, 12, 17),
        Adults = 2,
        Guest = new GuestRequest.Create
        {
            FirstName = "Marie",
            LastName = "Peeters",
            Email = "marie@example.com",
            PhoneNumber = "+32 499 99 99 99",
            AddressLine1 = "Stationsstraat 5",
            Country = "Belgium",
        },
        Rooms = [new() { RoomId = seed.RoomId, RateId = seed.RateId }],
        Extras = extras.Select(e => new BookingRequest.Create.ExtraSelection { ExtraServiceId = e.ExtraServiceId, Quantity = e.Quantity }).ToList(),
    };

    [Fact]
    public async Task ChargeEachExtraWithItsOwnVatAndTheRoomsWithTheGlobalVat()
    {
        var seed = await SeedAsync(nameof(ChargeEachExtraWithItsOwnVatAndTheRoomsWithTheGlobalVat));
        await using var _db = seed.DbContext;

        var result = await seed.Service.CreateAsync(Request(seed, (seed.TourId, 1)));

        result.IsSuccess.ShouldBeTrue();
        var room = await seed.DbContext.Set<Rise.Domain.Bookings.BookingRoom>().SingleAsync();
        room.VatPercentage.ShouldBe(10m);
        var line = await seed.DbContext.BillLines.SingleAsync();
        line.VatPercentage.ShouldBe(22m);
        line.UnitPrice.ShouldBe(61m);
    }

    [Fact]
    public async Task PutTheExtrasOnTheBillWithVat()
    {
        // arrange
        var seed = await SeedAsync(nameof(PutTheExtrasOnTheBillWithVat));
        await using var _ = seed.DbContext;

        // act, breakfast for the 3 days after arrival and the wine tasting for both guests
        var result = await seed.Service.CreateAsync(Request(seed, (seed.BreakfastId, 3), (seed.WineId, 2)));

        // assert, rooms 110 x 3 = 330, breakfast 16.50 x 3 days x 2 guests = 99, wine 49.50 x 2 = 99
        result.Status.ShouldBe(ResultStatus.Created);
        result.Value.TotalAmount.ShouldBe(528m);

        var lines = await seed.DbContext.BillLines.OrderBy(x => x.Id).ToListAsync();
        lines.Select(x => x.Description).ShouldBe(["Breakfast · 3 nights × 2 guests", "Wine tasting · 2 guests"]);
        lines.Select(x => x.Quantity).ShouldBe([6, 2]);
        lines.ShouldAllBe(x => x.VatPercentage == 10m);
        lines.Sum(x => x.Total).ShouldBe(198m);
    }

    /// <summary>
    /// client decision 15/10: no breakfast on the arrival day, so a stay of 3 nights has at most 3 breakfast days
    /// </summary>
    [Fact]
    public async Task RejectBreakfastOnTheArrivalDay()
    {
        // arrange
        var seed = await SeedAsync(nameof(RejectBreakfastOnTheArrivalDay));
        await using var _ = seed.DbContext;

        // act, 4 days would include the arrival day
        var result = await seed.Service.CreateAsync(Request(seed, (seed.BreakfastId, 4)));

        // assert, nothing saved
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.Single().ErrorMessage.ShouldBe("Breakfast can be added at most 3 times for this stay.");
        (await seed.DbContext.Bookings.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task RejectAnExtraThatIsNotActive()
    {
        // arrange
        var seed = await SeedAsync(nameof(RejectAnExtraThatIsNotActive));
        await using var _ = seed.DbContext;

        // act
        var result = await seed.Service.CreateAsync(Request(seed, (seed.SpaId, 1)));

        // assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.Single().ErrorMessage.ShouldBe("One of the selected extras is no longer available.");
        (await seed.DbContext.Bookings.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task ChargeTheExtrasAtCheckout()
    {
        // arrange
        var seed = await SeedAsync(nameof(ChargeTheExtrasAtCheckout));
        await using var _ = seed.DbContext;
        var created = await seed.Service.CreateAsync(Request(seed, (seed.WineId, 1)));

        // act
        var result = await seed.Service.CreateCheckoutSessionAsync(
            new BookingRequest.CreateCheckoutSession { BookingId = created.Value.BookingId });

        // assert, rooms 330 and wine 49.50
        result.IsSuccess.ShouldBeTrue();
        await seed.Stripe.Received(1).CreateCheckoutSessionAsync(
            Arg.Is<StripeCheckoutSessionRequest>(x => x.Amount == 379.50m),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ShowTheExtrasOnTheConfirmation()
    {
        // arrange, the checkout gives the session id Stripe sends back to the confirmation page
        var seed = await SeedAsync(nameof(ShowTheExtrasOnTheConfirmation));
        await using var _ = seed.DbContext;
        var created = await seed.Service.CreateAsync(Request(seed, (seed.WineId, 1)));
        await seed.Service.CreateCheckoutSessionAsync(new BookingRequest.CreateCheckoutSession { BookingId = created.Value.BookingId });

        // act
        var result = await seed.Service.GetDetailByCheckoutSessionAsync("cs_new");

        // assert
        var extra = result.Value.Extras.ShouldHaveSingleItem();
        extra.Description.ShouldBe("Wine tasting · 1 guest");
        extra.Total.ShouldBe(49.50m);
        extra.IncludesVat.ShouldBeTrue();
    }

    [Fact]
    public async Task RefuseAnExtraAlreadyIncludedInTheRate()
    {
        // arrange, the rate becomes a bed and breakfast package
        var seed = await SeedAsync(nameof(RefuseAnExtraAlreadyIncludedInTheRate));
        await using var _ = seed.DbContext;
        var room = await seed.DbContext.Rooms.Include(x => x.RoomType).ThenInclude(x => x.Rates).ThenInclude(x => x.IncludedServices).SingleAsync(x => x.Id == seed.RoomId);
        var breakfast = await seed.DbContext.ExtraServices.SingleAsync(x => x.Id == seed.BreakfastId);
        room.RoomType.Rates.Single(x => x.Id == seed.RateId).AddIncludedService(breakfast);
        await seed.DbContext.SaveChangesAsync();

        // act
        var result = await seed.Service.CreateAsync(Request(seed, (seed.BreakfastId, 3)));

        // assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("Breakfast is already included in the selected rate.");
        (await seed.DbContext.BillLines.CountAsync()).ShouldBe(0);
    }

    // the admin bill shows the booked extras as extra services, not as free lines, and refuses to add them a 2nd time
    [Fact]
    public async Task LinkTheBookedExtrasToTheCatalogue()
    {
        // arrange
        var seed = await SeedAsync(nameof(LinkTheBookedExtrasToTheCatalogue));
        await using var _ = seed.DbContext;

        // act
        await seed.Service.CreateAsync(Request(seed, (seed.BreakfastId, 3), (seed.WineId, 2)));

        // assert
        var lines = await seed.DbContext.BillLines.OrderBy(x => x.Id).ToListAsync();
        lines.Select(x => x.ExtraServiceId).ShouldBe([seed.BreakfastId, seed.WineId]);
    }
}
