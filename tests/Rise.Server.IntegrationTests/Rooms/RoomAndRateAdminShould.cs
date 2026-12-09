using System.Net;
using System.Net.Http.Json;
using Ardalis.Result;
using Rise.Server.IntegrationTests.Infrastructure;
using Rise.Shared.RatePricing;
using Rise.Shared.Rooms;
using Rise.Shared.RoomTypes;

namespace Rise.Server.IntegrationTests.Rooms;

/// <summary>The admin sets up rooms, rates and closures, the guest search shows the result.</summary>
[Collection(ApiCollection.Name)]
public class RoomAndRateAdminShould(RiseApiFactory factory)
{
    [Fact]
    public async Task PutANewRoomWithItsRateInTheGuestSearch()
    {
        var admin = await factory.GetAdminClientAsync();
        var guest = factory.CreateApiClient();
        var (checkIn, checkOut) = AdminApi.NextStay();

        var room = await admin.CreateRoomWithRateAsync(pricePerNight: 123m);

        var available = await AvailableAsync(guest, checkIn, checkOut);
        var roomType = available.Rooms.Single(x => x.RoomIds.Contains(room.RoomId));
        var rate = roomType.Rates.ShouldHaveSingleItem();
        rate.Id.ShouldBe(room.RateId);
        rate.PricePerNight.ShouldBe(123m);
    }

    [Fact]
    public async Task HideAClosedRoomFromTheGuestSearchUntilTheClosureIsSwitchedOff()
    {
        var admin = await factory.GetAdminClientAsync();
        var guest = factory.CreateApiClient();
        var (checkIn, checkOut) = AdminApi.NextStay();
        var room = await admin.CreateRoomWithRateAsync();

        var closureId = await (await admin.PostAsJsonAsync("/api/room-closures", new RoomClosureRequest.Create
        {
            RoomId = room.RoomId,
            From = checkIn,
            To = checkOut,
            Reason = "Painting",
        })).ReadValueAsync<int>();

        (await guest.FreeRoomIdsAsync(checkIn, checkOut)).ShouldNotContain(room.RoomId);

        (await admin.PutAsync($"/api/room-closures/{closureId}/deactivate", null)).EnsureSuccessStatusCode();

        (await guest.FreeRoomIdsAsync(checkIn, checkOut)).ShouldContain(room.RoomId);
    }

    /// <summary>
    /// the admin changes the price on the rates page, the guest sees and pays the new one
    /// </summary>
    [Fact]
    public async Task ChargeTheEditedPriceForANewBooking()
    {
        var admin = await factory.GetAdminClientAsync();
        var guest = factory.CreateApiClient();
        var (checkIn, checkOut) = AdminApi.NextStay(nights: 3);
        var room = await admin.CreateRoomWithRateAsync(pricePerNight: 100m);

        (await admin.PutAsJsonAsync("/api/rate-pricing", new RatePricingRequest.Edit
        {
            RateId = room.RateId,
            PricePerNight = 150m,
            IsActive = true,
            MinNights = 1,
        })).EnsureSuccessStatusCode();

        var rate = (await AvailableAsync(guest, checkIn, checkOut)).Rooms
            .Single(x => x.RoomIds.Contains(room.RoomId)).Rates.ShouldHaveSingleItem();
        rate.PricePerNight.ShouldBe(150m);

        var booking = await guest.BookAsync(checkIn, checkOut, room);
        booking.TotalAmount.ShouldBe(rate.TotalPrice);
    }

    [Fact]
    public async Task RejectARoomTypeWithoutAName()
    {
        var admin = await factory.GetAdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/room-types", new RoomTypeRequest.Create { Name = "" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("Room type name is required.");
    }

    [Fact]
    public async Task RefuseASecondRoomWithTheSameNumber()
    {
        var admin = await factory.GetAdminClientAsync();
        var room = await admin.CreateRoomWithRateAsync();
        var roomNumber = (await admin.GetFromJsonAsync<Result<IReadOnlyList<RoomAdminDto.Index>>>("/api/admin/rooms"))!
            .Value.Single(x => x.Id == room.RoomId).RoomNumber;

        var response = await admin.PostAsJsonAsync("/api/admin/rooms", new RoomRequest.Create
        {
            RoomNumber = roomNumber,
            RoomTypeId = room.RoomTypeId,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    private static async Task<RoomResponse.Available> AvailableAsync(HttpClient client, DateOnly checkIn, DateOnly checkOut)
        => (await client.GetFromJsonAsync<Result<RoomResponse.Available>>(
            $"/api/rooms/available?checkIn={checkIn:yyyy-MM-dd}&checkOut={checkOut:yyyy-MM-dd}&adults=1&rooms=1"))!.Value;
}
