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

        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public string Subject { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;

        public class Validator : AbstractValidator<Create>
        {
            public Validator()
            {
                RuleFor(x => x.Name)
                    .NotEmpty().WithMessage("Name is required.")
                    .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("Name is required.")
                    .Must(v => v is null || v.Trim().Length <= MaxNameLength)
                    .WithMessage($"Name must be at most {MaxNameLength} characters.");

                RuleFor(x => x.Email)
                    .NotEmpty().WithMessage("Email address is required.")
                    .EmailAddress().WithMessage("Please enter a valid email address.")
                    .Must(v => v is null || v.Trim().Length <= MaxEmailLength)
                    .WithMessage($"Email address must be at most {MaxEmailLength} characters.");

                RuleFor(x => x.PhoneNumber)
                    .Must(v => v is null || v.Trim().Length <= MaxPhoneLength)
                    .WithMessage($"Phone number must be at most {MaxPhoneLength} characters.");

                RuleFor(x => x.Subject)
                    .NotEmpty().WithMessage("Subject is required.")
                    .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("Subject is required.")
                    .Must(v => v is null || v.Trim().Length <= MaxSubjectLength)
                    .WithMessage($"Subject must be at most {MaxSubjectLength} characters.");

                RuleFor(x => x.Message)
                    .NotEmpty().WithMessage("Message is required.")
                    .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("Message is required.")
                    .Must(v => v is null || v.Trim().Length <= MaxMessageLength)
                    .WithMessage($"Message must be at most {MaxMessageLength} characters.");
            }
        }
    }
}
