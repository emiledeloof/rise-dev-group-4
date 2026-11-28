using Destructurama.Attributed;

namespace Rise.Shared.Identity.Accounts;

public static partial class AccountRequest
{
    public class ChangePassword
    {
        [LogMasked]
        public string? CurrentPassword { get; set; }

        [LogMasked]
        public string? NewPassword { get; set; }

        [LogMasked]
        public string? ConfirmPassword { get; set; }

        // same rules as the Identity password options in Server/Program.cs
        public class Validator : AbstractValidator<ChangePassword>
        {
            public Validator()
            {
                RuleFor(x => x.CurrentPassword).NotEmpty().WithMessage("Enter your current password.");
                RuleFor(x => x.NewPassword).NotEmpty().WithMessage("Enter a new password.")
                    .MinimumLength(12).WithMessage("Use at least 12 characters.")
                    .Matches("[A-Z]").WithMessage("Use at least one uppercase letter.")
                    .Matches("[a-z]").WithMessage("Use at least one lowercase letter.")
                    .Matches("[0-9]").WithMessage("Use at least one digit.")
                    .Matches("[^a-zA-Z0-9]").WithMessage("Use at least one special character.")
                    .NotEqual(x => x.CurrentPassword).WithMessage("The new password must differ from the current one.");
                RuleFor(x => x.ConfirmPassword).Equal(x => x.NewPassword).WithMessage("Passwords do not match.");
            }
        }
    }
}
