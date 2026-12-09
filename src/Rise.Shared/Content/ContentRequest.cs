using FluentValidation;
using Rise.Shared.Common;

namespace Rise.Shared.Content;

public static class ContentRequest
{
    public class UpdateEntry
    {
        public string FieldKey { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }

    public class UpdatePage
    {
        public string PageKey { get; set; } = string.Empty;
        public string Language { get; set; } = Languages.Default;
        public List<UpdateEntry> Entries { get; set; } = [];

        /// <summary>
        /// Default language only: the languages that follow the English value of a changed field keep the old one
        /// as their own, so the change is for English only. Ignored for the other languages.
        /// </summary>
        public bool EnglishOnly { get; set; }

        public class Validator : AbstractValidator<UpdatePage>
        {
            public Validator()
            {
                RuleFor(x => x.PageKey)
                    .NotEmpty()
                    .WithMessage("Page key is required.")
                    .MaximumLength(50);

                RuleFor(x => x.Language)
                    .NotEmpty()
                    .Must(l => Languages.IsSupported(l?.Trim().ToLowerInvariant()))
                    .WithMessage("Unsupported language.");

                RuleFor(x => x.Entries)
                    .NotNull()
                    .Must(entries => entries is null || entries
                        .Select(e => e.FieldKey?.Trim() ?? string.Empty)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Count() == entries.Count)
                    .WithMessage("Duplicate field keys are not allowed.");

                RuleForEach(x => x.Entries).ChildRules(entry =>
                {
                    entry.RuleFor(e => e.FieldKey)
                        .NotEmpty()
                        .MaximumLength(100);
                    entry.RuleFor(e => e.Value)
                        .NotNull();
                });
            }
        }
    }

    public class ResetPage
    {
        public string PageKey { get; set; } = string.Empty;
        public string Language { get; set; } = Languages.Default;

        public class Validator : AbstractValidator<ResetPage>
        {
            public Validator()
            {
                RuleFor(x => x.PageKey)
                    .NotEmpty()
                    .WithMessage("Page key is required.")
                    .MaximumLength(50);

                RuleFor(x => x.Language)
                    .NotEmpty()
                    .Must(l => Languages.IsSupported(l?.Trim().ToLowerInvariant()))
                    .WithMessage("Unsupported language.");
            }
        }
    }

    public class Translate
    {
        public string PageKey { get; set; } = string.Empty;

        /// <summary>
        /// language of the saved texts that are translated into the other languages
        /// </summary>
        public string Language { get; set; } = Languages.Default;

        /// <summary>
        /// only these texts, eg the ones just saved, empty for every text of the page
        /// </summary>
        public List<string>? FieldKeys { get; set; }

        public class Validator : AbstractValidator<Translate>
        {
            public Validator()
            {
                RuleFor(x => x.PageKey)
                    .NotEmpty()
                    .WithMessage("Page key is required.")
                    .MaximumLength(50);

                RuleFor(x => x.Language)
                    .NotEmpty()
                    .Must(l => Languages.IsSupported(l?.Trim().ToLowerInvariant()))
                    .WithMessage("Unsupported language.");

                RuleForEach(x => x.FieldKeys)
                    .NotEmpty()
                    .MaximumLength(100);
            }
        }
    }
}

public static class ContentResponse
{
    public class Pages
    {
        public required IReadOnlyList<ContentDto.PageSummary> Items { get; init; }
    }
}
