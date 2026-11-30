using Microsoft.AspNetCore.Components;
using Rise.Client.Components;
using Rise.Shared.Settings;

namespace Rise.Client.Settings;

/// <summary>
/// Admin settings page for updating general site settings such as the CIN.
/// </summary>
public partial class General : ComponentBase
{
    private bool _loaded;
    private bool _loadFailed;
    private string _savedCin = string.Empty;
    private readonly SiteSettingsRequest.UpdateCin _formModel = new();

    private string? _message;
    private bool _messageIsError;
    private bool _isSaving;

    private UnsavedChangesGuard _guard = default!;

    [Inject] public required ISiteSettingsAdminService SiteSettingsAdminService { get; set; }

    private bool IsDirty => _loaded && !_loadFailed && !string.Equals(_formModel.Cin, _savedCin, StringComparison.Ordinal);

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        var result = await SiteSettingsAdminService.GetAsync();
        _loadFailed = !result.IsSuccess;
        _loaded = true;

        if (_loadFailed)
        {
            ShowMessage("General settings could not be loaded.", isError: true);
            return;
        }

        _savedCin = result.Value.Cin;
        _formModel.Cin = result.Value.Cin;
    }

    private async Task SaveAsync()
    {
        _isSaving = true;
        _message = null;

        try
        {
            var result = await SiteSettingsAdminService.UpdateCinAsync(_formModel);

            if (!result.IsSuccess)
            {
                ShowMessage(FirstError(result, "CIN could not be saved."), isError: true);
                return;
            }

            _savedCin = result.Value.Cin;
            _formModel.Cin = result.Value.Cin;
            ShowMessage("CIN saved.", isError: false);
        }
        finally
        {
            _isSaving = false;
        }
    }

    private void ShowMessage(string message, bool isError)
    {
        _message = message;
        _messageIsError = isError;
    }

    private static string FirstError(Ardalis.Result.IResult result, string fallback)
        => result.Errors.FirstOrDefault(error => !string.IsNullOrWhiteSpace(error))
           ?? result.ValidationErrors.Select(error => error.ErrorMessage).FirstOrDefault(message => !string.IsNullOrWhiteSpace(message))
           ?? fallback;
}
