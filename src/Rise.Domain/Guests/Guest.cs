using Rise.Domain.Bookings;

namespace Rise.Domain.Guests;

/// <summary>
/// A guest is a person who books one or more rooms in the hotel.
/// </summary>
public class Guest : Entity
{
    private string _name = string.Empty;
    public string Name
    {
        get => _name;
        set => _name = Guard.Against.NullOrWhiteSpace(value).Trim();
    }

    private string _email = string.Empty;

    /// <summary>
    /// always stored in the form of <see cref="NormalizeEmail"/>, so one email is one guest whatever the guest typed
    /// </summary>
    public string Email
    {
        get => _email;
        set => _email = NormalizeEmail(value);
    }

    /// <summary>
    /// trims and lower-cases an email, the only form we store and look up.
    /// <para>
    /// Why: the email is how we find every booking of a person, for their history and for the GDPR access (art. 15)
    /// and erasure (art. 17) requests. PostgreSQL compares text with case, so before this Jan@Example.com and
    /// jan@example.com were two guests and their bookings were split over two rows, an erasure could miss one.
    /// </para>
    /// <para>
    /// Why lower-case is safe: the part before the @ may be case-sensitive in theory (RFC 5321) but no mail provider
    /// in use treats it so, and the booking link already compared the email without case (BookingService.GuestBooking).
    /// </para>
    /// <para>
    /// ! nothing else is changed on purpose: jan+hotel@gmail.com and jan@gmail.com, or the dots in a gmail address,
    /// are different mailboxes at other providers, merging them would mix the data of two people.
    /// </para>
    /// </summary>
    public static string NormalizeEmail(string email)
        => Guard.Against.NullOrWhiteSpace(email).Trim().ToLowerInvariant();

    private string _phone = string.Empty;
    public string Phone
    {
        get => _phone;
        set => _phone = Guard.Against.NullOrWhiteSpace(value).Trim();
    }

    /// <summary>
    /// The address is immutable and owned by the <see cref="Guest"/>. If you want to change the address, create a new <see cref="GuestAddress"/>.
    /// </summary>
    public GuestAddress Address { get; private set; } = default!;

    /// <summary>
    /// set by the admin on the guest list, the guest may then choose to pay on site at checkout instead of with Stripe
    /// </summary>
    public bool CanPayOnSite { get; set; }

    private readonly List<Booking> _bookings = [];
    public IReadOnlyList<Booking> Bookings => _bookings.AsReadOnly();

    /// <summary>
    /// Entity Framework Core Constructor
    /// </summary>
    private Guest()
    {
    }

    public Guest(string name, string email, string phone, GuestAddress address)
    {
        Name = name;
        Email = email;
        Phone = phone;
        Address = Guard.Against.Null(address);
    }

    public void ChangeAddress(GuestAddress address)
    {
        Address = Guard.Against.Null(address);
    }

    /// <summary>
    /// the name that replaces the real one once the personal data is erased
    /// </summary>
    public const string AnonymizedName = "Deleted guest";

    /// <summary>
    /// when the personal data was erased (GDPR art. 17), null while the guest is known
    /// </summary>
    public DateTime? AnonymizedAt { get; private set; }

    public bool IsAnonymized => AnonymizedAt is not null;

    /// <summary>
    /// the email that replaces the real one, unique per guest because the email column has a unique index,
    /// .invalid is a reserved domain, so no mail can ever go to it
    /// </summary>
    public static string AnonymizedEmail(int guestId) => $"deleted-{guestId}@{AnonymizedEmailDomain}";

    public const string AnonymizedEmailDomain = "deleted.invalid";

    /// <summary>true for the email of an erased guest, nothing must be sent to it</summary>
    public static bool IsAnonymizedEmail(string email)
        => email.EndsWith($"@{AnonymizedEmailDomain}", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// erases the name, email, phone and address for good, the row stays so the bookings and bills keep their guest
    /// the country stays, it says nothing about who the person is and the stats per country keep working
    /// ! the bills that must be kept have their own copy of the name and address, see <see cref="Booking.Settle"/>
    /// </summary>
    public void Anonymize(DateTime anonymizedAt)
    {
        if (IsAnonymized)
            throw new InvalidOperationException("The personal data of this guest is already erased.");

        // the setters refuse an empty value, the fields are written directly
        _name = AnonymizedName;
        _email = AnonymizedEmail(Id);
        _phone = string.Empty;
        Address = GuestAddress.Erased(Address.Country);
        AnonymizedAt = anonymizedAt;
    }
}
