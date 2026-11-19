using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace Rise.Services.Bookings;

/// <summary>
/// Signs the link a guest gets for their booking, /booking/details/{BookingNumber}/{Signature}.
/// The signature is an HMAC-SHA256 of the booking number with a secret key from configuration, it is never stored:
/// the server can make the link again at any time (confirmation page, email), a copy of the database can't make one.
/// Changing the key breaks every link already sent, so keep it like the Stripe key.
/// </summary>
public sealed class BookingLinkSigner
{
    public const string KeySetting = "BookingLinks:SigningKey";

    private const int MinKeyLength = 32;

    private readonly byte[] _key;

    public BookingLinkSigner(string? key)
    {
        if (key is null || key.Trim().Length < MinKeyLength)
            throw new InvalidOperationException(
                $"{KeySetting} must be a secret of at least {MinKeyLength} characters. " +
                "Development has one in appsettings.Development.json, other environments set the env var BookingLinks__SigningKey.");

        _key = Encoding.UTF8.GetBytes(key);
    }

    public static BookingLinkSigner FromConfiguration(IConfiguration configuration) => new(configuration[KeySetting]);

    /// <summary>
    /// 32 hex chars, the first 16 bytes of the HMAC, 128 bits nobody can guess.
    /// </summary>
    public string Sign(string bookingNumber)
        => Convert.ToHexStringLower(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(bookingNumber)), 0, 16);

    /// <summary>
    /// True when the signature belongs to this booking number, upper case is accepted for a link copied by hand.
    /// </summary>
    public bool IsValid(string bookingNumber, string signature)
        // ! FixedTimeEquals, a normal compare stops at the first wrong char, so its timing would leak how much was right
        => CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Sign(bookingNumber)),
            Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant()));
}
