using Microsoft.AspNetCore.Components;
using Rise.Shared.Identity.Accounts;

namespace Rise.Client.Identity;

public partial class ChangePassword
{
    [Inject] public required IAccountManager AccountManager { get; set; }

    private AccountRequest.ChangePassword Model = new();
    private string? _typed;
    private bool _busy;
    private bool _show;
    private bool _success;
    private IEnumerable<string> _errors = [];

    private IEnumerable<(string Label, bool Met)> Requirements =>
    [
        ("At least 12 characters", _typed?.Length >= 12),
        ("An uppercase letter", _typed?.Any(char.IsAsciiLetterUpper) == true),
        ("A lowercase letter", _typed?.Any(char.IsAsciiLetterLower) == true),
        ("A digit", _typed?.Any(char.IsAsciiDigit) == true),
        ("A special character", _typed?.Any(c => !char.IsAsciiLetterOrDigit(c)) == true),
    ];

    private async Task Submit()
    {
        _busy = true;
        _success = false;
        var result = await AccountManager.ChangePasswordAsync(Model);
        _busy = false;

        _errors = result.Errors.Concat(result.ValidationErrors.Select(e => e.ErrorMessage));
        if (result.IsSuccess)
        {
            _success = true;
            Model = new();
            _typed = null;
        }
    }
}
