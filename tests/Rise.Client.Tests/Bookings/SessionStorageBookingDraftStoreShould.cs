using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Shouldly;

namespace Rise.Client.Bookings;

/// <summary>
/// the booking progress in the sessionStorage of the tab (<see cref="SessionStorageBookingDraftStore"/>), with bUnit's js runtime
/// </summary>
public class SessionStorageBookingDraftStoreShould : BunitContext
{
    private const string Key = SessionStorageBookingDraftStore.Key;

    private static readonly BookingDraftSnapshot Snapshot = new(BookingDraftSnapshot.CurrentVersion,
        TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom], [], DraftGuest.From(TestDrafts.Guest),
        null, null, null, 0m);

    private SessionStorageBookingDraftStore Store => new(Services.GetRequiredService<IJSRuntime>());

    private static string Json(BookingDraftSnapshot snapshot) => JsonSerializer.Serialize(snapshot, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Fact]
    public void WriteTheProgressInTheSessionStorage()
    {
        JSInterop.SetupVoid("sessionStorage.setItem", _ => true);

        Store.Save(Snapshot);

        var arguments = JSInterop.VerifyInvoke("sessionStorage.setItem").Arguments;
        arguments[0].ShouldBe(Key);
        arguments[1].ShouldBe(Json(Snapshot));
    }

    [Fact]
    public void ReadTheProgressBack()
    {
        JSInterop.Setup<string?>("sessionStorage.getItem", Key).SetResult(Json(Snapshot));

        var loaded = Store.Load().ShouldNotBeNull();

        loaded.CheckIn.ShouldBe(TestDrafts.CheckIn);
        loaded.Rooms.ShouldHaveSingleItem().RoomName.ShouldBe("Double Room");
        loaded.Guest.ShouldBe(Snapshot.Guest);
    }

    [Fact]
    public void ReturnNothingForAnEmptyTab()
    {
        JSInterop.Setup<string?>("sessionStorage.getItem", Key).SetResult(null);

        Store.Load().ShouldBeNull();
    }

    [Fact]
    public void RemoveABrokenValue()
    {
        JSInterop.Setup<string?>("sessionStorage.getItem", Key).SetResult("{not json");
        JSInterop.SetupVoid("sessionStorage.removeItem", Key);

        Store.Load().ShouldBeNull();

        JSInterop.VerifyInvoke("sessionStorage.removeItem");
    }

    [Fact]
    public void IgnoreAnOlderVersion()
    {
        JSInterop.Setup<string?>("sessionStorage.getItem", Key).SetResult(Json(Snapshot with { Version = 0 }));

        Store.Load().ShouldBeNull();
    }

    [Fact]
    public void KeepWorkingWhenTheStorageIsBlocked()
    {
        JSInterop.SetupVoid("sessionStorage.setItem", _ => true).SetException(new JSException("QuotaExceededError"));

        Should.NotThrow(() => Store.Save(Snapshot));
    }
}
