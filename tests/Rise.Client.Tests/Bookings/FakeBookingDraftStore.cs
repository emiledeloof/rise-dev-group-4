namespace Rise.Client.Bookings;

/// <summary>
/// <see cref="IBookingDraftStore"/> in memory, stands for the sessionStorage of one browser tab
/// </summary>
public sealed class FakeBookingDraftStore : IBookingDraftStore
{
    public BookingDraftSnapshot? Stored { get; set; }

    public int Saves { get; private set; }

    public BookingDraftSnapshot? Load() => Stored;

    public void Save(BookingDraftSnapshot snapshot)
    {
        Stored = snapshot;
        Saves++;
    }

    public void Remove() => Stored = null;
}
