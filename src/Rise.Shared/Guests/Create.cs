using Destructurama.Attributed;
namespace Rise.Shared.Guests;

/// <summary>
/// Static partial class grouping all request DTOs for guests.
/// Allows future operations (e.g. Edit, Delete, Index) to be added in separate files under the same namespace.
/// </summary>
public static partial class GuestRequest
{
    /// <summary>
    /// Represents the input data required to register/create a new guest.
    /// This DTO is used both for form binding in Blazor and as the HTTP request body sent to the API.
    /// </summary>
    // ! the personal fields are masked in the logs (GDPR), the request logger writes every request at debug level
    public class Create
    {
        /// <summary>
        /// The guest's first name.
        /// </summary>
        [LogMasked]
        public string FirstName { get; set; } = string.Empty;

        /// <summary>
        /// The guest's last name.
        /// </summary>
        [LogMasked]
        public string LastName { get; set; } = string.Empty;

        /// <summary>
        /// The guest's email address (used for booking confirmations; unique in the database).
        /// </summary>
        [LogMasked]
        public string Email { get; set; } = string.Empty;

        /// <summary>
        /// The guest's phone number.
        /// </summary>
        [LogMasked]
        public string PhoneNumber { get; set; } = string.Empty;

        /// <summary>
        /// The primary address line (e.g., street and house number).
        /// </summary>
        [LogMasked]
        public string AddressLine1 { get; set; } = string.Empty;

        /// <summary>
        /// Optional secondary address line (e.g., apartment, suite, floor).
        /// </summary>
        [LogMasked]
        public string? AddressLine2 { get; set; }

        /// <summary>
        /// The country of residence (constrained to max 100 characters in the database).
        /// </summary>
        public string Country { get; set; } = string.Empty;

        /// <summary>
        /// FluentValidation validator for <see cref="Create"/>.
        /// Automatically discovered by FastEndpoints on the server,
        /// and shared directly with the Blazor client via &lt;FluentValidationValidator /&gt;.
        /// </summary>
        public class Validator : AbstractValidator<Create>
        {
            public Validator()
            {
                // First name: required, max 120 characters (FirstName + LastName fits within DB column max 250)
                RuleFor(x => x.FirstName)
                    .NotEmpty().WithMessage("First name is required.")
                    .MaximumLength(120).WithMessage("First name must not exceed 120 characters.");

                // Last name: required, max 120 characters
                RuleFor(x => x.LastName)
                    .NotEmpty().WithMessage("Last name is required.")
                    .MaximumLength(120).WithMessage("Last name must not exceed 120 characters.");

                // Email: required, valid email format, max 250 characters
                RuleFor(x => x.Email)
                    .NotEmpty().WithMessage("Email address is required.")
                    .EmailAddress().WithMessage("Please enter a valid email address.")
                    .MaximumLength(250).WithMessage("Email address must not exceed 250 characters.");

                // Phone: required, max 50 characters (matches column limit in GuestConfiguration)
                RuleFor(x => x.PhoneNumber)
                    .NotEmpty().WithMessage("Phone number is required.")
                    .MaximumLength(50).WithMessage("Phone number must not exceed 50 characters.");

                // Phone: digits with the usual separators, a + only at the start
                // always with its country code, the form adds it, with "Other" the guest has to type it
                // 7 to 15 digits with the country code, 15 is the international maximum (E.164)
                // stops at the 1st broken rule so the guest gets one message at a time
                RuleFor(x => x.PhoneNumber)
                    .Cascade(CascadeMode.Stop)
                    .Must(HaveOnlyPhoneCharacters).WithMessage("A phone number can only contain digits, spaces and + - . ( ).")
                    .Must(StartWithACountryCode).WithMessage(CountryCodeMissing)
                    .Must(HaveAValidNumberOfDigits).WithMessage($"A phone number has {MinPhoneDigits} to {MaxPhoneDigits} digits, country code included.")
                    .When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));

                // AddressLine1: required, max 250 characters
                RuleFor(x => x.AddressLine1)
                    .NotEmpty().WithMessage("Address line 1 is required.")
                    .MaximumLength(250).WithMessage("Address line 1 must not exceed 250 characters.");

                // AddressLine2: optional, but cannot exceed 250 characters if provided
                RuleFor(x => x.AddressLine2)
                    .MaximumLength(250).WithMessage("Address line 2 must not exceed 250 characters.")
                    .When(x => !string.IsNullOrWhiteSpace(x.AddressLine2));

                // Country: required, max 100 characters (matches column limit in GuestConfiguration)
                RuleFor(x => x.Country)
                    .NotEmpty().WithMessage("Country is required.")
                    .MaximumLength(100).WithMessage("Country must not exceed 100 characters.");
            }

            /// <summary>shortest number accepted with its country code, eg +352 621 123 for Luxembourg</summary>
            public const int MinPhoneDigits = 7;

            /// <summary>longest number allowed by the international numbering plan (E.164)</summary>
            public const int MaxPhoneDigits = 15;

            // digits, spaces and the usual separators, a + only as the 1st character
            private static bool HaveOnlyPhoneCharacters(string phone)
            {
                var number = phone.Trim();
                var rest = number.StartsWith('+') ? number[1..] : number;
                return rest.All(c => char.IsAsciiDigit(c) || c is ' ' or '-' or '.' or '(' or ')');
            }

            /// <summary>shown when the number has no country code, eg "0470 12 34 56" with "Other" in the form</summary>
            public const string CountryCodeMissing = "Add the country code, starting with +, eg +32 470 12 34 56.";

            private static bool StartWithACountryCode(string phone) =>
                phone.TrimStart().StartsWith('+');

            private static bool HaveAValidNumberOfDigits(string phone)
            {
                var digits = phone.Count(char.IsAsciiDigit);
                return digits is >= MinPhoneDigits and <= MaxPhoneDigits;
            }
        }
    }
}

/// <summary>
/// Static partial class grouping all response DTOs for guests.
/// </summary>
public static partial class GuestResponse
{
    /// <summary>
    /// Response payload returned after successfully creating a new guest.
    /// Returns the database-generated ID.
    /// </summary>
    public class Create
    {
        /// <summary>
        /// The database ID of the newly created guest.
        /// </summary>
        public int GuestId { get; set; }
    }
}
