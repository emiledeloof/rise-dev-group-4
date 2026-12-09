namespace Rise.Shared.Settings;

/// <summary>
/// Requests for managing general site settings.
/// </summary>
public static class SiteSettingsRequest
{
    public class UpdateCin
    {
        public const int MaxCinLength = 50;

        public string Cin { get; set; } = string.Empty;

        public class Validator : AbstractValidator<UpdateCin>
        {
            public Validator()
            {
                RuleFor(x => x.Cin)
                    .NotEmpty()
                    .WithMessage("CIN is required.")
                    .Must(cin => !string.IsNullOrWhiteSpace(cin))
                    .WithMessage("CIN is required.")
                    .Must(cin => cin is null || cin.Trim().Length <= MaxCinLength)
                    .WithMessage($"CIN must be at most {MaxCinLength} characters.");
            }
        }
    }
}
