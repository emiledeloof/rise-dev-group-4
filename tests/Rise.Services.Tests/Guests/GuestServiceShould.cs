using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Services.Guests;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Guests;

namespace Rise.Services.Tests.Guests;

/// <summary>
/// guests on a real postgres: creating one, and the admin list with its counts, sort and search translated to sql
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
            // ! not Remove: the soft delete trigger keeps the row but ef still deletes the owned address, which postgres refuses
            var dan = dbContext.Guests.Single(g => g.Name == "Dan Claes");
            dan.IsDeleted = true;
            await dbContext.SaveChangesAsync();
        }

        var page = await IndexAsync();

        page.Guests.ShouldNotContain(g => g.Name == "Dan Claes");
        page.TotalCount.ShouldBe(3);
    }

    [Fact]
    public async Task AllowPaymentOnSiteWhenTheEmailIsWrittenWithOtherCapitals()
    {
        // arrange, a guest the admin allowed to pay on site
        await using var dbContext = database.CreateDbContext();
        dbContext.Guests.Add(new Guest("Jan Janssens", "jan.janssens@example.com", "+32 470 12 34 56",
            new GuestAddress("Koningstraat 12", null, "Belgium"))
        { CanPayOnSite = true });
        await dbContext.SaveChangesAsync();

        // act, the same email as the booking form would send it, with capitals and spaces
        var eligible = await GuestService.IsOnSitePaymentEligibleAsync(dbContext, " Jan.Janssens@Example.COM ", CancellationToken.None);

        // assert, same lookup as the booking, which finds this guest too
        eligible.ShouldBeTrue();
    }

    [Fact]
    public async Task CreateGuestWhenValid()
    {
        // Arrange
        await using var dbContext = database.CreateDbContext();
        var service = new GuestService(dbContext);

        var request = new GuestRequest.Create
        {
            FirstName = "John",
            LastName = "Doe",
            Email = "john.doe@example.com",
            PhoneNumber = "+32 123 456 789",
            AddressLine1 = "Kerkstraat 1",
            AddressLine2 = "Bus 2",
            Country = "Belgium"
        };

        // Act
        var result = await service.CreateAsync(request);

        // Assert
        // 1. Result assertion
        result.IsSuccess.ShouldBeTrue();
        result.Status.ShouldBe(ResultStatus.Created);
        result.Value.ShouldNotBeNull();
        result.Value.GuestId.ShouldBeGreaterThan(0);

        // 2. Database state assertion
        var savedGuest = await dbContext.Guests.FirstOrDefaultAsync(g => g.Id == result.Value.GuestId);
        savedGuest.ShouldNotBeNull();
        savedGuest.Name.ShouldBe("John Doe");
        savedGuest.Email.ShouldBe("john.doe@example.com");
        savedGuest.Phone.ShouldBe("+32 123 456 789");
        savedGuest.Address.ShouldNotBeNull();
        savedGuest.Address.AddressLine1.ShouldBe("Kerkstraat 1");
        savedGuest.Address.AddressLine2.ShouldBe("Bus 2");
        savedGuest.Address.Country.ShouldBe("Belgium");
    }

    [Fact]
    public async Task ReturnConflictWhenGuestEmailAlreadyExists()
    {
        // Arrange
        await using var dbContext = database.CreateDbContext();

        // Seed an existing guest with the target email
        var existingAddress = new GuestAddress("Main Street 10", null, "Belgium");
        var existingGuest = new Guest("Existing Person", "existing.guest@example.com", "+32 987 654 321", existingAddress);
        dbContext.Guests.Add(existingGuest);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var service = new GuestService(dbContext);

        // Attempt to create a new guest with the same email address
        var duplicateRequest = new GuestRequest.Create
        {
            FirstName = "Jane",
            LastName = "Doe",
            Email = "existing.guest@example.com",
            PhoneNumber = "+32 111 222 333",
            AddressLine1 = "Other Street 5",
            Country = "Belgium"
        };

        // Act
        var result = await service.CreateAsync(duplicateRequest);

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.ShouldNotBeEmpty();
        result.Errors.ShouldContain(e => e.Contains("already exists"));
        result.Errors.ShouldNotContain(e => e.Contains("existing.guest@example.com"));

        // Verify only 1 guest exists in the database
        var totalGuests = await dbContext.Guests.CountAsync();
        totalGuests.ShouldBe(1);
    }

    [Fact]
    public async Task TrimTheSpacesTypedAroundTheFields()
    {
        await using var dbContext = database.CreateDbContext();

        var result = await new GuestService(dbContext).CreateAsync(new GuestRequest.Create
        {
            FirstName = "  John ",
            LastName = " Doe  ",
            Email = " john.doe@example.com ",
            PhoneNumber = " +32 123 456 789 ",
            AddressLine1 = "Kerkstraat 1",
            Country = "Belgium",
        });

        result.IsSuccess.ShouldBeTrue();
        var savedGuest = await dbContext.Guests.SingleAsync();
        savedGuest.Name.ShouldBe("John Doe");
        savedGuest.Email.ShouldBe("john.doe@example.com");
        savedGuest.Phone.ShouldBe("+32 123 456 789");
    }

    [Fact]
    public async Task ReturnConflictWhenTheSameEmailHasSpacesAround()
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.Guests.Add(new Guest("Existing Person", "existing.guest@example.com", "+32 987 654 321",
            new GuestAddress("Main Street 10", null, "Belgium")));
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        // * the email is trimmed before the check, so a space typed by mistake does not create a second guest
        var result = await new GuestService(dbContext).CreateAsync(new GuestRequest.Create
        {
            FirstName = "Jane",
            LastName = "Doe",
            Email = "  existing.guest@example.com ",
            PhoneNumber = "+32 111 222 333",
            AddressLine1 = "Other Street 5",
            Country = "Belgium",
        });

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await dbContext.Guests.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task ReturnConflictWhenTheSameEmailIsWrittenWithOtherCapitals()
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.Guests.Add(new Guest("Existing Person", "existing.guest@example.com", "+32 987 654 321",
            new GuestAddress("Main Street 10", null, "Belgium")));
        await dbContext.SaveChangesAsync();

        // * same mailbox in other capitals, it must not become a second guest
        var result = await new GuestService(dbContext).CreateAsync(new GuestRequest.Create
        {
            FirstName = "Jane",
            LastName = "Doe",
            Email = "Existing.Guest@Example.COM",
            PhoneNumber = "+32 111 222 333",
            AddressLine1 = "Other Street 5",
            Country = "Belgium",
        });

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await dbContext.Guests.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task KeepTheOptionalSecondAddressLineEmpty()
    {
        await using var dbContext = database.CreateDbContext();

        var result = await new GuestService(dbContext).CreateAsync(new GuestRequest.Create
        {
            FirstName = "John",
            LastName = "Doe",
            Email = "john.doe@example.com",
            PhoneNumber = "+32 123 456 789",
            AddressLine1 = "Kerkstraat 1",
            AddressLine2 = null,
            Country = "Belgium",
        });

        result.IsSuccess.ShouldBeTrue();
        (await dbContext.Guests.SingleAsync()).Address.AddressLine2.ShouldBeNull();
    }
}
