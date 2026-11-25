using Microsoft.AspNetCore.Components;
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

    private string? _message;
    private bool _messageIsError;

    private ExtraServiceRequest.Form? _formModel;
    private string? _formError;
    private bool _isSaving;
    private readonly HashSet<int> _pendingActivations = [];
    private IReadOnlyList<VatRateDto.Index> _vatRates = [];

    [Inject] public required IExtraServiceService ExtraServiceService { get; set; }
    [Inject] public required IVatRateService VatRateService { get; set; }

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

        ShowMessage("The VAT rates could not be loaded.", isError: true);
    }

    private async Task LoadAsync()
    {
        var result = await ExtraServiceService.GetIndexAsync();
        _loadFailed = !result.IsSuccess;

        if (_loadFailed)
        {
            ShowMessage("The extra services could not be loaded.", isError: true);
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
                _formError = FirstError(result, "The extra service could not be saved.");
                return;
            }

            var savedName = _formModel.Name;
            var isEdit = _formModel is ExtraServiceRequest.Edit;

            CloseForm();
            await LoadAsync();

            ShowMessage(isEdit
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
                ShowMessage(FirstError(result, "Could not update service status."), isError: true);
                return;
            }

            service.IsActive = targetActive;
            _message = null;
        }
        catch (Exception)
        {
            ShowMessage("Could not update the extra service status. Please try again.", isError: true);
        }
        finally
        {
            _pendingActivations.Remove(service.Id);
        }
    }

    private void ShowMessage(string message, bool isError = false)
    {
        _message = message;
        _messageIsError = isError;
    }

    private static string FirstError(Ardalis.Result.IResult result, string fallback)
    {
        if (result.Errors.Any())
            return result.Errors.First();

        if (result.ValidationErrors.Any())
            return result.ValidationErrors.First().ErrorMessage;

        return fallback;
    }
}
