using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Contact;
using Rise.Shared.Settings;

namespace Rise.Client.Pages;

/// <summary>
/// Public contact page where guests can submit an enquiry to the estate owners.
/// </summary>
public partial class Contact : LocalizedComponentBase
{
    private ContactFormRequest.Create _model = new();
    private bool _isSubmitting;
    private bool _submitted;
    private bool _isErrorSummaryVisible;
    private string? _submitError;
    private string? _contactEmail;

    [Inject] public required IContactService ContactService { get; set; }
    [Inject] public required ISiteSettingsService SiteSettingsService { get; set; }

    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();
        await LoadContactEmailAsync();
    }

    private async Task LoadContactEmailAsync()
    {
        try
        {
            var result = await SiteSettingsService.GetAsync();
            if (result.IsSuccess && !string.IsNullOrWhiteSpace(result.Value.ContactEmail))
                _contactEmail = result.Value.ContactEmail.Trim();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not load contact email from site settings.");
        }
    }

    private void ShowErrorSummary() => _isErrorSummaryVisible = true;

    private async Task SubmitAsync()
    {
        _isSubmitting = true;
        _isErrorSummaryVisible = false;
        _submitError = null;

        try
        {
            var result = await ContactService.SubmitAsync(_model);

            if (!result.IsSuccess)
            {
                _submitError = result.Errors.FirstOrDefault(e => !string.IsNullOrWhiteSpace(e))
                               ?? result.ValidationErrors.Select(e => e.ErrorMessage).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                               ?? Text["ContactErrorMessage"];
                return;
            }

            _submitted = true;
            _model = new();
        }
        finally
        {
            _isSubmitting = false;
        }
    }

    private void ResetForm()
    {
        _model = new();
        _submitted = false;
        _isErrorSummaryVisible = false;
        _submitError = null;
    }
}
