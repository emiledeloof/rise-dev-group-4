using System.Net.Http.Json;
using Ardalis.Result;
using Rise.Shared.Bookings;
using Rise.Shared.Guests;
using Rise.Shared.Rates;
using Rise.Shared.Rooms;
using Rise.Shared.RoomTypes;

namespace Rise.Server.IntegrationTests.Infrastructure;

/// <summary>A room created over the api, with the one rate of its room type.</summary>
public record TestRoom(int RoomTypeId, string RoomTypeName, int RoomId, int RateId);

/// <summary>
/// Arrange steps over the api, used by every test class.
/// ! the tests share one database without reset, so every helper creates its own data with a unique name
/// </summary>
public static class AdminApi
{
    private static int nextStay;

    /// <summary>A short name no other test uses, eg IT-3f9a1c2b.</summary>
    public static string UniqueName(string prefix = "IT") => $"{prefix}-{Guid.NewGuid():N}"[..(prefix.Length + 9)];

    /// <summary>A future stay of the given nights that no other test of the run uses.</summary>
    public static (DateOnly CheckIn, DateOnly CheckOut) NextStay(int nights = 2)
    {
        var checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(60 + Interlocked.Increment(ref nextStay) * 7);
        return (checkIn, checkIn.AddDays(nights));
    }

    /// <summary>Reads the Result body every endpoint sends.</summary>
    public static async Task<Result<T>> ReadResultAsync<T>(this HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<Result<T>>())!;

    /// <summary>Reads the value of a successful answer, fails the test with the body otherwise.</summary>
    public static async Task<T> ReadValueAsync<T>(this HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"{(int)response.StatusCode} {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.ReadResultAsync<T>()).Value;
    }

    /// <summary>Creates a room type, one room and one rate the way the admin does it in the admin pages.</summary>
    /// <param name="refundPolicyId">makes the rate refundable with this policy</param>
    public static async Task<TestRoom> CreateRoomWithRateAsync(this HttpClient admin, decimal pricePerNight = 100m, int? refundPolicyId = null)
    {
        var roomType = await (await admin.PostAsJsonAsync("/api/room-types", new RoomTypeRequest.Create
        {
            Name = UniqueName("Type"),
            MaxGuests = 2,
        })).ReadValueAsync<RoomTypeResponse.Create>();

        var roomId = await (await admin.PostAsJsonAsync("/api/admin/rooms", new RoomRequest.Create
        {
            RoomNumber = UniqueName("R"),
            RoomTypeId = roomType.Id,
        })).ReadValueAsync<int>();

        var rate = await (await admin.PostAsJsonAsync("/api/rates", new RateRequest.Create
        {
            Name = UniqueName("Rate"),
            PricePerNight = pricePerNight,
            Description = refundPolicyId is null ? "No refund after booking" : "Refundable",
            RoomName = roomType.Name,
            IsRefundable = refundPolicyId is not null,
            RefundPolicyId = refundPolicyId,
        })).ReadValueAsync<RateResponse.Create>();

        return new TestRoom(roomType.Id, roomType.Name, roomId, rate.Id);
    }

    /// <summary>The booking a guest sends from the booking page.</summary>
    public static BookingRequest.Create BookingRequestFor(DateOnly checkIn, DateOnly checkOut, string email, params TestRoom[] rooms) => new()
    {
        CheckIn = checkIn,
        CheckOut = checkOut,
        Adults = 2,
        PaymentOption = BookingPaymentOptions.Stripe,
        Rooms = [.. rooms.Select(room => new BookingRequest.Create.RoomSelection { RoomId = room.RoomId, RateId = room.RateId })],
        Guest = GuestFor(email),
    };

    /// <summary>A guest with a valid address, only the email changes.</summary>
    public static GuestRequest.Create GuestFor(string email, string lastName = "Lovelace") => new()
    {
        FirstName = "Ada",
        LastName = lastName,
        Email = email,
        PhoneNumber = "+32 470 12 34 56",
        AddressLine1 = "Main street 1",
        Country = "Belgium",
    };

    /// <summary>A guest email no other test uses.</summary>
    public static string UniqueEmail() => $"{UniqueName("guest").ToLowerInvariant()}@integration.test";

    /// <summary>Books the rooms as an anonymous guest.</summary>
    public static Task<BookingResponse.Create> BookAsync(this HttpClient client, DateOnly checkIn, DateOnly checkOut, params TestRoom[] rooms)
        => client.BookAsync(checkIn, checkOut, UniqueEmail(), rooms);

    /// <summary>Books the rooms as an anonymous guest with this email.</summary>
    public static async Task<BookingResponse.Create> BookAsync(this HttpClient client, DateOnly checkIn, DateOnly checkOut, string email, params TestRoom[] rooms)
        => await (await client.PostAsJsonAsync("/api/bookings", BookingRequestFor(checkIn, checkOut, email, rooms)))
            .ReadValueAsync<BookingResponse.Create>();

    /// <summary>The ids of the rooms the guest search shows for the stay.</summary>
    public static async Task<List<int>> FreeRoomIdsAsync(this HttpClient client, DateOnly checkIn, DateOnly checkOut)
    {
        var result = await client.GetFromJsonAsync<Result<RoomResponse.Available>>(
            $"/api/rooms/available?checkIn={checkIn:yyyy-MM-dd}&checkOut={checkOut:yyyy-MM-dd}&adults=1&rooms=1");
        return [.. result!.Value.Rooms.SelectMany(x => x.RoomIds)];
    }
}
