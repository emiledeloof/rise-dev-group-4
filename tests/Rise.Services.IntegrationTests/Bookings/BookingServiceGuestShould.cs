using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Services.Bookings;
using Rise.Services.IntegrationTests.Infrastructure;
using Rise.Shared.Bookings;
using Rise.Shared.Guests;

namespace Rise.Services.IntegrationTests.Bookings;

/// <summary>
/// the guest of a booking on a real postgres, where text comparisons care about upper and lower case
/// </summary>
[Collection(DatabaseCollection.Name)]
public class BookingServiceGuestShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>
    /// the same email written the same way twice reuses the guest, the in memory tests cannot prove the sql
    /// </summary>
    [Fact]
    public async Task ReuseTheGuestWhenTheSameEmailBooksAgain()
    {
        var (roomId, rateId) = await ArrangeOneRoomAsync();

        await BookAsync(roomId, rateId, "jan@example.com", checkInDay: 10);
        await BookAsync(roomId, rateId, "jan@example.com", checkInDay: 20);

        await using var check = database.CreateDbContext();
        (await check.Guests.CountAsync()).ShouldBe(1);
    }

    /// <summary>
    /// the anonymous booking form proves nobody owns the email, a 2nd booking with the same email keeps the saved guest as it is
    /// </summary>
    [Fact]
    public async Task KeepTheGuestDetailsWhenSomeoneElseBooksWithTheSameEmail()
    {
        var (roomId, rateId) = await ArrangeOneRoomAsync();

        await BookAsync(roomId, rateId, "jan@example.com", checkInDay: 10);
        await BookAsync(roomId, rateId, "jan@example.com", checkInDay: 20, firstName: "Eve", phone: "+32 499 00 00 00", addressLine1: "Elsewhere 1");

        await using var check = database.CreateDbContext();
        var guest = await check.Guests.Include(x => x.Bookings).SingleAsync();
        guest.Name.ShouldBe("Jan Janssens");
        guest.Phone.ShouldBe("+32 470 12 34 56");
        guest.Address.AddressLine1.ShouldBe("Koningstraat 12");
        guest.Bookings.Count.ShouldBe(2);
    }

    /// <summary>
    /// ! an email does not care about case, Jan@Example.com and jan@example.com are the same guest
    /// postgres compares text with case, so today a second guest is created and the guest list shows them twice
    /// </summary>
    [Fact(Skip = "known bug, the guest email is compared with case so a returning guest is created twice, remove Skip once fixed")]
    public async Task ReuseTheGuestWhenTheEmailIsWrittenWithOtherCapitals()
    {
        var (roomId, rateId) = await ArrangeOneRoomAsync();

        await BookAsync(roomId, rateId, "jan@example.com", checkInDay: 10);
        await BookAsync(roomId, rateId, "Jan@Example.com", checkInDay: 20);

        await using var check = database.CreateDbContext();
        (await check.Guests.CountAsync()).ShouldBe(1);
    }

    // 1 room with 1 rate, vat off
    private async Task<(int RoomId, int RateId)> ArrangeOneRoomAsync()
    {
        var roomType = new RoomType("Double Room");
        var room = new Room("101", roomType);
        var rate = roomType.AddRate("Flexible", 120m);

        await using var dbContext = database.CreateDbContext();
        dbContext.GeneralSettings.Add(new GeneralSettings(false, 0m));
        dbContext.AddRange(roomType, room);
        await dbContext.SaveChangesAsync();

        return (room.Id, rate.Id);
    }

    // books 2 nights in june 2027, each call is its own request with its own db context
    // ? creating a booking never calls stripe, the payment only starts at checkout
    private async Task BookAsync(int roomId, int rateId, string email, int checkInDay,
        string firstName = "Jan", string phone = "+32 470 12 34 56", string addressLine1 = "Koningstraat 12")
    {
        await using var dbContext = database.CreateDbContext();
        var service = new BookingService(dbContext, null!, new ConfigurationBuilder().Build(), new FakeLanguageProvider());

        var result = await service.CreateAsync(new BookingRequest.Create
        {
            CheckIn = new DateOnly(2027, 6, checkInDay),
            CheckOut = new DateOnly(2027, 6, checkInDay + 2),
            Adults = 2,
            Rooms = [new() { RoomId = roomId, RateId = rateId }],
            Guest = new GuestRequest.Create
            {
                FirstName = firstName,
                LastName = "Janssens",
                Email = email,
                PhoneNumber = phone,
                AddressLine1 = addressLine1,
                Country = "Belgium",
            },
        });

        result.IsSuccess.ShouldBeTrue();
    }
}
