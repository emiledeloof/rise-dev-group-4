using Rise.Shared.Guests;

namespace Rise.Client.Bookings;

/// <summary>
/// What of the <see cref="BookingDraft"/> is kept in the browser tab, see <see cref="SessionStorageBookingDraftStore"/>.
/// ! an allow list on purpose: only the stay, the picked rooms and extras and the guest form, never a card number or
/// security code (the card is typed on Stripe's page, not here) and nothing of the admin flows
/// </summary>
public sealed record BookingDraftSnapshot(
    int Version,
    DateOnly CheckIn,
    DateOnly CheckOut,
    int Adults,
    IReadOnlyList<DraftRoom> Rooms,
    IReadOnlyList<DraftExtra> Extras,
    DraftGuest? Guest,
    DraftGuest? GuestInProgress,
    string? Remarks,
    string? PromotionCode,
    decimal PromotionDiscount)
{
    /// <summary>
    /// raised when the shape changes, an older snapshot is then ignored instead of read wrong
    /// </summary>
    public const int CurrentVersion = 1;
}

/// <summary>
/// the fields of the guest form, copied one by one so a field added to the form later is not stored without a decision
/// </summary>
public sealed record DraftGuest(
    string FirstName,
    string LastName,
    string Email,
    string PhoneNumber,
    string AddressLine1,
    string? AddressLine2,
    string Country)
{
    public static DraftGuest From(GuestRequest.Create guest) => new(
        guest.FirstName,
        guest.LastName,
        guest.Email,
        guest.PhoneNumber,
        guest.AddressLine1,
        guest.AddressLine2,
        guest.Country);

    public GuestRequest.Create ToRequest() => new()
    {
        FirstName = FirstName,
        LastName = LastName,
        Email = Email,
        PhoneNumber = PhoneNumber,
        AddressLine1 = AddressLine1,
        AddressLine2 = AddressLine2,
        Country = Country,
    };
}
