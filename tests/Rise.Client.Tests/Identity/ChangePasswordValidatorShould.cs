using Rise.Shared.Identity.Accounts;
using Shouldly;

namespace Rise.Client.Identity;

public class ChangePasswordValidatorShould
{
    private static AccountRequest.ChangePassword Request(string newPassword, string? confirm = null) => new()
    {
        CurrentPassword = "Rise-Admin-2026!",
        NewPassword = newPassword,
        ConfirmPassword = confirm ?? newPassword,
    };

    [Fact]
    public void AcceptAStrongPassword()
    {
        var result = new AccountRequest.ChangePassword.Validator().Validate(Request("Vigna-Maria-2027"));

        result.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("Short-1a")]
    [InlineData("no-uppercase-2027")]
    [InlineData("NO-LOWERCASE-2027")]
    [InlineData("No-Digits-Here-Ok")]
    [InlineData("NoSpecialChar2027")]
    [InlineData("Rise-Admin-2026!")]
    public void RejectAPasswordNotMeetingTheRequirements(string newPassword)
    {
        var result = new AccountRequest.ChangePassword.Validator().Validate(Request(newPassword));

        result.Errors.ShouldContain(e => e.PropertyName == nameof(AccountRequest.ChangePassword.NewPassword));
    }

    [Fact]
    public void RejectAConfirmationThatDoesNotMatch()
    {
        var result = new AccountRequest.ChangePassword.Validator().Validate(Request("Vigna-Maria-2027", "Vigna-Maria-2028"));

        result.Errors.ShouldContain(e => e.ErrorMessage == "Passwords do not match.");
    }
}
