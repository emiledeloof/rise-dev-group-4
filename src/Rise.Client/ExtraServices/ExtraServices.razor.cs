using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Client.VatRates;
using Rise.Shared.ExtraServices;
using Rise.Shared.VatRates;

namespace Rise.Client.ExtraServices;

/// <summary>
/// Code-behind for the admin extra services management page.
/// </summary>
public partial class ExtraServices : ComponentBase
{
    private IReadOnlyList<ExtraServiceDto.Index>? _services;
    private bool _loadFailed;

    // stays on the page, the table is not really empty
    private string? _loadError;

    private ExtraServiceRequest.Form? _formModel;
    private string? _formError;
    private bool _isSaving;
    private readonly HashSet<int> _pendingActivations = [];
    private IReadOnlyList<VatRateDto.Index> _vatRates = [];

    [Inject] public required IExtraServiceService ExtraServiceService { get; set; }
    [Inject] public required IVatRateService VatRateService { get; set; }
    [Inject] public required ToastService Toasts { get; set; }

    protected override async Task OnInitializedAsync()
    {
        await LoadVatRatesAsync();
        await LoadAsync();
    }

    private async Task LoadVatRatesAsync()
    {
        var result = await VatRateService.GetIndexAsync();
        if (result.IsSuccess)
        {
            _vatRates = result.Value.VatRates;
            return;
        }

        _loadError = "The VAT rates could not be loaded.";
    }

    private async Task LoadAsync()
    {
        var result = await ExtraServiceService.GetIndexAsync();
        _loadFailed = !result.IsSuccess;

        if (_loadFailed)
        {
            _loadError = "The extra services could not be loaded.";
            _services = [];
            return;
        }

        _services = result.Value.Services.ToList();
    }

    private void OpenCreateForm()
    {
        _formError = null;
        _formModel = new ExtraServiceRequest.Create
        {
            Price = 15m,
            Cadence = ChargeCadence.PerNight,
            IsPerPerson = true,
            VatPercentage = VatRateOptions.Default(_vatRates)
        };
    }

    private void OpenEditForm(ExtraServiceDto.Index service)
    {
        _formError = null;
        _formModel = new ExtraServiceRequest.Edit
        {
            Id = service.Id,
            Name = service.Name,
            Description = service.Description,
            Price = service.Price,
            Cadence = service.Cadence,
            IsPerPerson = service.IsPerPerson,
            VatPercentage = VatRateOptions.Match(_vatRates, service.VatPercentage),
            IsActive = service.IsActive
        };
    }

    private void CloseForm()
    {
        _formModel = null;
        _formError = null;
    }

    private async Task SaveAsync()
    {
        _isSaving = true;
        _formError = null;

        try
        {
            Ardalis.Result.IResult result = _formModel switch
            {
                ExtraServiceRequest.Edit edit => await ExtraServiceService.EditAsync(edit),
                ExtraServiceRequest.Create create => await ExtraServiceService.CreateAsync(create),
                _ => throw new InvalidOperationException("The form has no model.")
            };

            if (result.Status != ResultStatus.Ok)
            {
                _formError = result.FirstError("The extra service could not be saved.");
                return;
            }

            var savedName = _formModel.Name;
            var isEdit = _formModel is ExtraServiceRequest.Edit;

            CloseForm();
            await LoadAsync();

            Toasts.Success(isEdit
                ? $"Service '{savedName}' was updated."
                : $"Service '{savedName}' was created.");
        }
        finally
        {
            _isSaving = false;
        }
    }

    private async Task SetServiceActiveAsync(ExtraServiceDto.Index service, ChangeEventArgs args)
    {
        if (args.Value is not bool targetActive || targetActive == service.IsActive)
            return;

        if (!_pendingActivations.Add(service.Id))
            return;

        try
        {
            var result = targetActive
                ? await ExtraServiceService.ActivateAsync(service.Id)
                : await ExtraServiceService.DeactivateAsync(service.Id);

            if (!result.IsSuccess)
            {
                Toasts.Error(result.FirstError("Could not update service status."));
                return;
            }

            service.IsActive = targetActive;
        }
        catch (Exception)
        {
            Toasts.Error("Could not update the extra service status. Please try again.");
        }
        finally
        {
            _pendingActivations.Remove(service.Id);
        }
    }

}
