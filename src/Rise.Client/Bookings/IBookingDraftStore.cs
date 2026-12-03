namespace Rise.Client.Bookings;

/// <summary>
/// Keeps the progress of the <see cref="BookingDraft"/> in the browser, so a reload or a detour to another page
/// doesn't lose it. Synchronous, so the draft is complete before the first page asks for it.
/// </summary>
public interface IBookingDraftStore
{
    /// <returns>the saved progress, null when there is none or it can't be read</returns>
    BookingDraftSnapshot? Load();

    void Save(BookingDraftSnapshot snapshot);

    void Remove();
}
