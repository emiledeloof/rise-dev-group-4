using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Client.VatRates;
using Rise.Shared.Common;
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
    private bool _vatRatesLoadFailed;

    private ExtraServiceRequest.Form? _formModel;
    private string? _formError;
    private bool _isSaving;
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

        _vatRatesLoadFailed = true;
    }

    private async Task LoadAsync()
    {
        var result = await ExtraServiceService.GetIndexAsync();
        _loadFailed = !result.IsSuccess;

        if (_loadFailed)
        {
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
            VatPercentage = VatRateOptions.Default(_vatRates),
            Translations = Translations(new Dictionary<string, ExtraServiceDto.Texts>()),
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
            IsActive = service.IsActive,
            Translations = Translations(service.Translations),
        };
    }

    // a copy with a row for every language other than english, so each tab has its own fields to bind to
    private static Dictionary<string, ExtraServiceDto.Texts> Translations(IReadOnlyDictionary<string, ExtraServiceDto.Texts> existing)
        => Languages.Supported.Where(language => language != Languages.Default).ToDictionary(
            language => language,
            language => existing.GetValueOrDefault(language) is { } texts
                ? new ExtraServiceDto.Texts { Name = texts.Name, Description = texts.Description }
                : new ExtraServiceDto.Texts());

    // a language tab gets a dot when it has any text, so the admin sees which languages are still missing
    private bool HasTranslation(string language)
        => _formModel?.Translations?.GetValueOrDefault(language) is { } texts
           && (!string.IsNullOrWhiteSpace(texts.Name) || !string.IsNullOrWhiteSpace(texts.Description));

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

    private async Task SetServiceActiveAsync(ExtraServiceDto.Index service, bool targetActive)
    {
        try
        {
            var result = targetActive
                ? await ExtraServiceService.ActivateAsync(service.Id)
                : await ExtraServiceService.DeactivateAsync(service.Id);

            var success = targetActive
                ? $"Extra service '{service.Name}' activated."
                : $"Extra service '{service.Name}' deactivated.";

            if (!Toasts.FromResult(result, success, "Could not update service status."))
                return;

            service.IsActive = targetActive;
        }
        catch (Exception)
        {
            Toasts.Error("Could not update the extra service status. Please try again.");
        }
    }

}
