using Destructurama.Attributed;

namespace Rise.Shared.Contact;

/// <summary>
/// Requests for submitting a public contact enquiry.
/// </summary>
public static class ContactFormRequest
{
    public class Create
    {
        public const int MaxNameLength = 150;
        public const int MaxEmailLength = 254;
        public const int MaxPhoneLength = 50;
        public const int MaxSubjectLength = 200;
        public const int MaxMessageLength = 4000;

        [LogMasked]
        public string Name { get; set; } = string.Empty;

        [LogMasked]
        public string Email { get; set; } = string.Empty;

        [LogMasked]
        public string? PhoneNumber { get; set; }

        public string Subject { get; set; } = string.Empty;

        [LogMasked]
        public string Message { get; set; } = string.Empty;

        public class Validator : AbstractValidator<Create>
        {
            public Validator()
            {
                RuleFor(x => x.Name)
                    .Cascade(CascadeMode.Stop)
                    .NotEmpty().WithMessage("Name is required.")
                    .Must(v => v.Trim().Length <= MaxNameLength)
                    .WithMessage($"Name must be at most {MaxNameLength} characters.");

                RuleFor(x => x.Email)
                    .Cascade(CascadeMode.Stop)
                    .NotEmpty().WithMessage("Email address is required.")
                    .Must(IsValidEmail).WithMessage("Please enter a valid email address.")
                    .Must(v => v.Trim().Length <= MaxEmailLength)
                    .WithMessage($"Email address must be at most {MaxEmailLength} characters.");

                RuleFor(x => x.PhoneNumber)
                    .Cascade(CascadeMode.Stop)
                    .Must(v => v is null || v.Trim().Length <= MaxPhoneLength)
                    .WithMessage($"Phone number must be at most {MaxPhoneLength} characters.");

                RuleFor(x => x.Subject)
                    .Cascade(CascadeMode.Stop)
                    .NotEmpty().WithMessage("Subject is required.")
                    .Must(v => v.Trim().Length <= MaxSubjectLength)
                    .WithMessage($"Subject must be at most {MaxSubjectLength} characters.");

                RuleFor(x => x.Message)
                    .Cascade(CascadeMode.Stop)
                    .NotEmpty().WithMessage("Message is required.")
                    .Must(v => v.Trim().Length <= MaxMessageLength)
                    .WithMessage($"Message must be at most {MaxMessageLength} characters.");
            }

            private static bool IsValidEmail(string value)
            {
                var trimmed = value.Trim();
                var atIndex = trimmed.IndexOf('@');
                return atIndex > 0
                    && atIndex < trimmed.Length - 1
                    && atIndex == trimmed.LastIndexOf('@')
                    && !trimmed.Any(char.IsWhiteSpace);
            }
        }
    }
}
