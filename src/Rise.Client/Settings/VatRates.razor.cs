using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Rise.Client.Components;
using Rise.Client.Common;
using Rise.Shared.VatRates;

namespace Rise.Client.Settings;

/// <summary>
/// admin settings page to create, edit and delete the VAT rates
/// </summary>
public partial class VatRates : ComponentBase
{
    // null while loading
    private IReadOnlyList<VatRateDto.Index>? _rates;
    private bool _loadFailed;

    // create or edit model, null when the form is closed
    private VatRateRequest.Form? _formModel;
    private string? _formSnapshot;
    private string? _formError;
    private bool _isSaving;

    // rate that asks "delete this rate?", only 1 at a time
    private int? _confirmDeleteId;
    private bool _isDeleting;

    private UnsavedChangesGuard _guard = default!;

    [Inject] public required IVatRateService VatRateService { get; set; }

    /// <summary>
    /// feedback after a save or a delete
    /// </summary>
    [Inject] public required ToastService Toasts { get; set; }

    // the form differs from what it was when it opened
    private bool IsDirty => _formModel is not null && Snapshot(_formModel) != _formSnapshot;

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        var result = await VatRateService.GetIndexAsync();
        _loadFailed = !result.IsSuccess;

        if (_loadFailed)
        {
            _rates = [];
            return;
        }

        _rates = result.Value.VatRates;
    }

    private Task OpenCreateFormAsync()
        => OpenFormAsync(new VatRateRequest.Create());

    private Task OpenEditFormAsync(VatRateDto.Index rate)
        => OpenFormAsync(new VatRateRequest.Edit
        {
            VatRateId = rate.Id,
            Name = rate.Name,
            Percentage = rate.Percentage,
        });

    private async Task OpenFormAsync(VatRateRequest.Form form)
    {
        if (!await _guard.ConfirmDiscardAsync())
            return;

        _confirmDeleteId = null;
        _formError = null;
        _formModel = form;
        _formSnapshot = Snapshot(form);
    }

    private async Task CancelFormAsync()
    {
        if (await _guard.ConfirmDiscardAsync())
            CloseForm();
    }

    private void CloseForm()
    {
        _formModel = null;
        _formSnapshot = null;
        _formError = null;
    }

    /// <summary>
    /// only called when the validator accepts the form
    /// </summary>
    private async Task SaveAsync()
    {
        _isSaving = true;
        _formError = null;

        try
        {
            Ardalis.Result.IResult result = _formModel switch
            {
                VatRateRequest.Edit edit => await VatRateService.EditAsync(edit),
                VatRateRequest.Create create => await VatRateService.CreateAsync(create),
                _ => throw new InvalidOperationException("The form has no model."),
            };

            // form stays open so the admin can fix it, for example a pct that already exists
            if (result.Status != ResultStatus.Ok)
            {
                _formError = result.FirstError("The VAT rate could not be saved.");
                return;
            }

            var percentage = _formModel!.Percentage;
            CloseForm();
            Toasts.Success($"VAT rate of {Format.Percent(percentage)} saved.");
            await LoadAsync();
        }
        finally
        {
            _isSaving = false;
        }
    }

    private void AskDelete(VatRateDto.Index rate)
    {
        _confirmDeleteId = rate.Id;
    }

    private void CancelDelete() => _confirmDeleteId = null;

    private async Task DeleteAsync(VatRateDto.Index rate)
    {
        _isDeleting = true;

        try
        {
            var result = await VatRateService.DeleteAsync(rate.Id);
            _confirmDeleteId = null;

            // eg still used by an extra service, the server names what uses it
            if (!result.IsSuccess)
            {
                Toasts.Error(result.FirstError("The VAT rate could not be deleted."));
                return;
            }

            Toasts.Success($"VAT rate of {Format.Percent(rate.Percentage)} deleted.");
            await LoadAsync();
        }
        finally
        {
            _isDeleting = false;
        }
    }

    // json of the form, compared to know if the admin changed something
    private static string Snapshot(VatRateRequest.Form form) => JsonSerializer.Serialize(form, form.GetType());
}
