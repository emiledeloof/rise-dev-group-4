using System.Text.RegularExpressions;
using FluentValidation;
using Rise.Shared.Common;

namespace Rise.Shared.Email;

public static partial class EmailTemplateRequest
{
    [GeneratedRegex(@"<head\b.*?</head\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex HeadRegex();

    [GeneratedRegex(@"<[^>]*>|&nbsp;", RegexOptions.IgnoreCase)]
    private static partial Regex TagRegex();

    // the editor keeps the html shell when everything is deleted, so only text outside the tags counts
    private static bool HasVisibleContent(string? html) =>
        !string.IsNullOrWhiteSpace(TagRegex().Replace(HeadRegex().Replace(html ?? string.Empty, string.Empty), string.Empty));

    public class GetByKey
    {
        public string Key { get; set; } = string.Empty;

        /// <summary>
        /// language version to show, from the query string
        /// </summary>
        public string Language { get; set; } = Languages.Default;

        public class Validator : AbstractValidator<GetByKey>
        {
            public Validator()
            {
                RuleFor(x => x.Key)
                    .NotEmpty().WithMessage("Template key is required.");
                RuleFor(x => x.Language)
                    .NotEmpty()
                    .Must(l => Languages.IsSupported(l?.Trim().ToLowerInvariant()))
                    .WithMessage("Unsupported language.");
            }
        }
    }

    public class Edit
    {
        public int Id { get; set; }

        /// <summary>
        /// language of the version that is saved, the other languages stay as they are
        /// </summary>
        public string Language { get; set; } = Languages.Default;

        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;

        public class Validator : AbstractValidator<Edit>
        {
            public Validator()
            {
                RuleFor(x => x.Id).GreaterThan(0);
                RuleFor(x => x.Language)
                    .NotEmpty()
                    .Must(l => Languages.IsSupported(l?.Trim().ToLowerInvariant()))
                    .WithMessage("Unsupported language.");
                RuleFor(x => x.Subject)
                    .NotEmpty().WithMessage("Subject is required.")
                    .MaximumLength(200).WithMessage("Subject cannot exceed 200 characters.");
                RuleFor(x => x.Body)
                    .NotEmpty().WithMessage("Email content is required.")
                    .Must(HasVisibleContent).WithMessage("Email content is required.");
            }
        }
    }

    /// <summary>
    /// Machine translates the saved version of one language into all other languages, replacing their versions.
    /// </summary>
    public class Translate
    {
        public int Id { get; set; }

        /// <summary>
        /// language of the saved version that is translated
        /// </summary>
        public string Language { get; set; } = Languages.Default;

        public class Validator : AbstractValidator<Translate>
        {
            public Validator()
            {
                RuleFor(x => x.Id).GreaterThan(0);
                RuleFor(x => x.Language)
                    .NotEmpty()
                    .Must(l => Languages.IsSupported(l?.Trim().ToLowerInvariant()))
                    .WithMessage("Unsupported language.");
            }
        }
    }

    /// <summary>
    /// Sends the saved template, filled with the data of a booking, to an address of the admin's choice.
    /// </summary>
    public class SendTest
    {
        public string Key { get; set; } = string.Empty;

        /// <summary>
        /// language version of the template that is sent
        /// </summary>
        public string Language { get; set; } = Languages.Default;

        public string BookingNumber { get; set; } = string.Empty;
        public string RecipientEmail { get; set; } = string.Empty;

        public class Validator : AbstractValidator<SendTest>
        {
            public Validator()
            {
                RuleFor(x => x.Key)
                    .NotEmpty().WithMessage("Template key is required.");
                RuleFor(x => x.Language)
                    .NotEmpty()
                    .Must(l => Languages.IsSupported(l?.Trim().ToLowerInvariant()))
                    .WithMessage("Unsupported language.");
                RuleFor(x => x.BookingNumber)
                    .NotEmpty().WithMessage("Booking number is required.");
                RuleFor(x => x.RecipientEmail)
                    .NotEmpty().WithMessage("Email address is required.")
                    .EmailAddress().WithMessage("Enter a valid email address.");
            }
        }
    }
}
