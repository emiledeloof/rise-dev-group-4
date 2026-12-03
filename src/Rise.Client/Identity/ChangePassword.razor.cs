using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Identity.Accounts;

namespace Rise.Client.Identity;

public partial class ChangePassword
{
    [Inject] public required IAccountManager AccountManager { get; set; }
    [Inject] public required ToastService Toasts { get; set; }

    private AccountRequest.ChangePassword Model = new();
    private string? _typed;
    private bool _busy;
    private bool _show;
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
        var result = await AccountManager.ChangePasswordAsync(Model);
        _busy = false;

        _errors = result.Errors.Concat(result.ValidationErrors.Select(e => e.ErrorMessage));
        if (result.IsSuccess)
        {
            Toasts.Success("Your password has been changed.");
            Model = new();
            _typed = null;
        }
    }
}
