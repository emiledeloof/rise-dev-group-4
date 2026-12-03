using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Services.Guests;
using Rise.Services.IntegrationTests.Infrastructure;
using Rise.Shared.Guests;

namespace Rise.Services.IntegrationTests.Guests;

/// <summary>
/// admin guest list on a real postgres, the in memory provider cannot prove the counts, the sort and the search translate to sql
/// </summary>
[Collection(DatabaseCollection.Name)]
public class GuestServiceShould(PostgresFixture database) : IAsyncLifetime
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static Guest NewGuest(string name, string email, string phone = "+32 470 12 34 56")
        => new(name, email, phone, new GuestAddress("Koningstraat 12", null, "Belgium"));

    // a booking of one room from checkIn to checkOut, days relative to today
    private static Booking Stay(Guest guest, Room room, Rate rate, string number, int checkIn, int checkOut)
    {
        var booking = new Booking(number, guest, Today.AddDays(checkIn), Today.AddDays(checkOut), 1);
        booking.AddRoom(room, rate);
        return booking;
    }

    /// <summary>
    /// ann stays now, bob came twice before, cara only has a cancelled booking, dan never booked
    /// </summary>
    private async Task ArrangeGuestsAsync()
    {
        var type = new RoomType("Double Room");
        var rate = type.AddRate("Standard", 100m);
        var room = new Room("101", type);

        var ann = NewGuest("Ann Peeters", "ann@example.com");
        var bob = NewGuest("Bob Maes", "Bob.Maes@Example.com", "+39 333 111 2222");
        var cara = NewGuest("Cara Janssens", "cara@example.com");
        var dan = NewGuest("Dan Claes", "dan@example.com");

        var annNow = Stay(ann, room, rate, "20260101-0001", -1, 2);
        var bobOld = Stay(bob, room, rate, "20260101-0002", -60, -58);
        var bobLast = Stay(bob, room, rate, "20260101-0003", -30, -27);
        var caraCancelled = Stay(cara, room, rate, "20260101-0004", 10, 12);
        caraCancelled.CancelRooms([new RoomCancellation(caraCancelled.Rooms.Single(), 0m)], DateTime.UtcNow, "Changed plans");

        await using var dbContext = database.CreateDbContext();
        dbContext.AddRange(room, ann, bob, cara, dan, annNow, bobOld, bobLast, caraCancelled);
        await dbContext.SaveChangesAsync();
    }

    private async Task<GuestResponse.Index> IndexAsync(string searchTerm = "", int skip = 0, int take = 20)
    {
        await using var dbContext = database.CreateDbContext();
        var result = await new GuestService(dbContext).GetIndexAsync(new GuestRequest.Index { SearchTerm = searchTerm, Skip = skip, Take = take });
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    [Fact]
    public async Task ListTheGuestStayingNowFirstThenTheLatestStaysThenTheOthers()
    {
        await ArrangeGuestsAsync();

        var page = await IndexAsync();

        page.Guests.Select(g => g.Name).ShouldBe(["Ann Peeters", "Bob Maes", "Cara Janssens", "Dan Claes"]);
        page.TotalCount.ShouldBe(4);
    }

    [Fact]
    public async Task ShowTheContactDetailsAndTheStaysOfAGuest()
    {
        await ArrangeGuestsAsync();

        var bob = (await IndexAsync()).Guests.Single(g => g.Name == "Bob Maes");

        // typed with capitals, stored in lower case (Guest.NormalizeEmail)
        bob.Email.ShouldBe("bob.maes@example.com");
        bob.Phone.ShouldBe("+39 333 111 2222");
        bob.StayCount.ShouldBe(2);
        bob.LastCheckIn.ShouldBe(Today.AddDays(-30));
        bob.LastCheckOut.ShouldBe(Today.AddDays(-27));
        bob.IsStaying.ShouldBeFalse();
    }

    [Fact]
    public async Task MarkTheGuestStayingNow()
    {
        await ArrangeGuestsAsync();

        var guests = (await IndexAsync()).Guests;

        guests.Single(g => g.IsStaying).Name.ShouldBe("Ann Peeters");
    }

    [Fact]
    public async Task NotCountAStayThatIsNotOverYet()
    {
        await ArrangeGuestsAsync();

        var ann = (await IndexAsync()).Guests.Single(g => g.Name == "Ann Peeters");

        ann.StayCount.ShouldBe(0);
        ann.IsStaying.ShouldBeTrue();
    }

    [Fact]
    public async Task NotCountAFullyCancelledBooking()
    {
        await ArrangeGuestsAsync();

        var cara = (await IndexAsync()).Guests.Single(g => g.Name == "Cara Janssens");

        cara.StayCount.ShouldBe(0);
        cara.LastCheckIn.ShouldBeNull();
    }

    [Theory]
    [InlineData("bob.maes")] // email, other case
    [InlineData("MAES")] // name, other case
    [InlineData("333 111")] // phone
    public async Task FindAGuestByNameEmailOrPhone(string searchTerm)
    {
        await ArrangeGuestsAsync();

        var page = await IndexAsync(searchTerm);

        page.Guests.ShouldHaveSingleItem().Name.ShouldBe("Bob Maes");
        page.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task ReturnOnePageAndTheTotalCount()
    {
        await ArrangeGuestsAsync();

        var page = await IndexAsync(skip: 2, take: 2);

        page.Guests.Select(g => g.Name).ShouldBe(["Cara Janssens", "Dan Claes"]);
        page.TotalCount.ShouldBe(4);
    }

    [Fact]
    public async Task LeaveDeletedGuestsOut()
    {
        await ArrangeGuestsAsync();
        await using (var dbContext = database.CreateDbContext())
        {
            var dan = dbContext.Guests.Single(g => g.Name == "Dan Claes");
            dbContext.Guests.Remove(dan);
            await dbContext.SaveChangesAsync();
        }

        var page = await IndexAsync();

        page.Guests.ShouldNotContain(g => g.Name == "Dan Claes");
        page.TotalCount.ShouldBe(3);
    }
}
