using System.Text.Json;
using Microsoft.JSInterop;

namespace Rise.Client.Bookings;

/// <summary>
/// <see cref="IBookingDraftStore"/> in the sessionStorage of the tab: it survives a reload and leaving the site
/// and coming back with Back, it is gone when the tab is closed, so a shared computer keeps nothing.
/// Another device or a private window has its own storage and sees nothing (see docs/GDPR.md).
/// </summary>
public sealed class SessionStorageBookingDraftStore(IJSRuntime jsRuntime) : IBookingDraftStore
{
    public const string Key = "rise.bookingDraft";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public BookingDraftSnapshot? Load()
    {
        try
        {
            var json = Storage()?.Invoke<string?>("sessionStorage.getItem", Key);
            if (string.IsNullOrWhiteSpace(json))
                return null;

            var snapshot = JsonSerializer.Deserialize<BookingDraftSnapshot>(json, JsonOptions);
            return snapshot?.Version == BookingDraftSnapshot.CurrentVersion ? snapshot : null;
        }
        catch (Exception)
        {
            // * a broken or old value is only progress, starting again is better than a page that fails
            Remove();
            return null;
        }
    }

    public void Save(BookingDraftSnapshot snapshot)
    {
        try
        {
            Storage()?.InvokeVoid("sessionStorage.setItem", Key, JsonSerializer.Serialize(snapshot, JsonOptions));
        }
        catch (Exception)
        {
            // storage full or blocked by the browser, the booking still works without it
        }
    }

    public void Remove()
    {
        try
        {
            Storage()?.InvokeVoid("sessionStorage.removeItem", Key);
        }
        catch (Exception)
        {
            // blocked storage, there is nothing to remove then
        }
    }

    // in WebAssembly the runtime is in-process, so the draft can be read before the first page renders
    private IJSInProcessRuntime? Storage() => jsRuntime as IJSInProcessRuntime;
}
