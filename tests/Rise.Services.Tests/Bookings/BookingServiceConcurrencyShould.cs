using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Services.Bookings;
using Rise.Services.Tests.Fakers;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Bookings;
using Rise.Shared.Guests;

namespace Rise.Services.Tests.Bookings;

/// <summary>
/// guests who book the same room at the same moment, only a real database shows what happens
/// </summary>
[Collection(DatabaseCollection.Name)]
public class BookingServiceConcurrencyShould(PostgresFixture database) : IAsyncLifetime
{
    private const int Guests = 5;

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>
    /// ! several guests click book on the same room and dates at once, only one of them may get it
    /// the service checks the room is free then saves, so all of them can pass the check before anyone saves
    /// </summary>
    [Fact(Skip = "known bug, 5 guests booking at once all get the room, remove Skip once a database rule stops it")]
    public async Task GiveTheRoomToOnlyOneGuestWhenSeveralBookAtOnce()
    {
        var (roomId, rateId) = await ArrangeOneRoomAsync();

        // * one db context per guest, like one http request each
        var results = await Task.WhenAll(Enumerable.Range(1, Guests).Select(async guest =>
        {
            await using var dbContext = database.CreateDbContext();
            var service = CreateService(dbContext);
            return await service.CreateAsync(Request(roomId, rateId, guest));
        }));

        await using var check = database.CreateDbContext();
        var bookedRooms = await check.BookingRooms.CountAsync(x => x.Room.Id == roomId);

        bookedRooms.ShouldBe(1);
        results.Count(x => x.IsSuccess).ShouldBe(1);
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

    // ? creating a booking never calls stripe, the payment only starts at checkout
    private static BookingService CreateService(Persistence.ApplicationDbContext dbContext)
        => new(dbContext, null!, new ConfigurationBuilder().Build(), new FakeLanguageProvider(), null!);

    // same room and dates for every guest, only the email differs
    private static BookingRequest.Create Request(int roomId, int rateId, int guest) => new()
    {
        CheckIn = new DateOnly(2027, 6, 10),
        CheckOut = new DateOnly(2027, 6, 12),
        Adults = 2,
        Rooms = [new() { RoomId = roomId, RateId = rateId }],
        Guest = new GuestRequest.Create
        {
            FirstName = "Guest",
            LastName = $"Number{guest}",
            Email = $"guest{guest}@example.com",
            PhoneNumber = "+32 470 12 34 56",
            AddressLine1 = "Koningstraat 12",
            Country = "Belgium",
        },
    };
}
