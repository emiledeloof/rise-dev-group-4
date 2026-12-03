using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Npgsql;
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
    /// the list, its sort, the popup and the calendar all run Booking.ContactNameExpression in sql,
    /// so each booking shows who booked it, the in memory tests cannot prove the rule translates
    /// </summary>
    [Fact]
    public async Task ShowWhoBookedEachBookingInTheAdminQueries()
    {
        var (roomId, rateId) = await ArrangeOneRoomAsync();
        await BookAsync(roomId, rateId, "jan@example.com", checkInDay: 10);
        await BookAsync(roomId, rateId, "jan@example.com", checkInDay: 20, firstName: "Eve", phone: "+32 499 00 00 00");

        await using var dbContext = database.CreateDbContext();
        var admin = new BookingAdminService(dbContext, null!);
        var eveBookingId = await dbContext.Bookings.Where(x => x.CheckIn.Day == 20).Select(x => x.Id).SingleAsync();

        var list = await admin.GetIndexAsync(new BookingRequest.Index { Skip = 0, Take = 10, OrderBy = "GuestName" });
        var summary = await admin.GetSummaryAsync(eveBookingId);
        var matrix = await admin.GetMatrixAsync(new BookingRequest.Matrix { WindowStart = new DateOnly(2027, 6, 1), WindowDays = 30 });

        // one guest, but sorted and shown by who booked, Eve before Jan
        list.Value.Bookings.Select(x => x.GuestName).ShouldBe(["Eve Janssens", "Jan Janssens"]);
        summary.Value.GuestName.ShouldBe("Eve Janssens");
        summary.Value.GuestPhone.ShouldBe("+32 499 00 00 00");
        matrix.Value.Rows.Single().Bookings.OrderBy(x => x.CheckIn).Select(x => x.GuestName).ShouldBe(["Jan Janssens", "Eve Janssens"]);
    }

    /// <summary>
    /// an email does not care about case, Jan@Example.com and jan@example.com are the same guest
    /// postgres compares text with case, this only works because the email is stored and looked up in lower case
    /// </summary>
    [Fact]
    public async Task ReuseTheGuestWhenTheEmailIsWrittenWithOtherCapitals()
    {
        var (roomId, rateId) = await ArrangeOneRoomAsync();

        await BookAsync(roomId, rateId, "jan@example.com", checkInDay: 10);
        await BookAsync(roomId, rateId, "Jan@Example.com", checkInDay: 20);

        await using var check = database.CreateDbContext();
        var guest = await check.Guests.Include(x => x.Bookings).SingleAsync();
        guest.Email.ShouldBe("jan@example.com");
        guest.Bookings.Count.ShouldBe(2);
    }

    /// <summary>
    /// the database refuses an email with capitals, even when the domain is bypassed with raw sql
    /// </summary>
    [Fact]
    public async Task RefuseAnEmailWithCapitalsInTheDatabase()
    {
        var (roomId, rateId) = await ArrangeOneRoomAsync();
        await BookAsync(roomId, rateId, "jan@example.com", checkInDay: 10);

        await using var dbContext = database.CreateDbContext();
        var act = () => dbContext.Database.ExecuteSqlRawAsync("""UPDATE "Guest" SET "Email" = 'Jan@Example.com'""");

        (await act.ShouldThrowAsync<PostgresException>()).ConstraintName.ShouldBe("CK_Guest_Email_LowerCase");
    }

    /// <summary>
    /// the migration on data written before it: duplicates in other capitals become one guest with all the bookings,
    /// the oldest guest is kept as it is, the other emails are stored in lower case
    /// </summary>
    [Fact]
    public async Task MergeTheGuestsThatOnlyDifferByCapitalsWhenMigrating()
    {
        var (roomId, rateId) = await ArrangeOneRoomAsync();
        await BookAsync(roomId, rateId, "jan@example.com", checkInDay: 10);
        await BookAsync(roomId, rateId, "jan.second@example.com", checkInDay: 20, firstName: "Eve", phone: "+32 499 00 00 00");
        await BookAsync(roomId, rateId, "marie@example.com", checkInDay: 25);

        // back to the schema before the migration, where emails were stored as typed
        await using (var before = database.CreateDbContext())
        {
            var migrator = before.GetService<IMigrator>();
            await migrator.MigrateAsync(MigrationBefore);
            await before.Database.ExecuteSqlRawAsync("""UPDATE "Guest" SET "Email" = ' Jan@Example.COM' WHERE "Email" = 'jan.second@example.com'""");
            await before.Database.ExecuteSqlRawAsync("""UPDATE "Guest" SET "Email" = 'MARIE@Example.com' WHERE "Email" = 'marie@example.com'""");
            await migrator.MigrateAsync();
        }

        await using var check = database.CreateDbContext();
        var guests = await check.Guests.Include(x => x.Bookings).OrderBy(x => x.Id).ToListAsync();
        guests.Count.ShouldBe(2);
        guests[0].Email.ShouldBe("jan@example.com");
        guests[0].Name.ShouldBe("Jan Janssens");
        guests[0].Phone.ShouldBe("+32 470 12 34 56");
        guests[0].Bookings.Count.ShouldBe(2);
        guests[1].Email.ShouldBe("marie@example.com");
        guests[1].Bookings.Count.ShouldBe(1);
    }

    // the migration just before NormalizeGuestEmail
    private const string MigrationBefore = "20261202110713_AddReadAtToContactRequest";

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
