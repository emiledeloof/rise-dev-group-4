using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Rise.Client.VatRates;
using Rise.Shared.RatePricing;
using Rise.Shared.Settings;
using Rise.Shared.VatRates;

namespace Rise.Client.Settings;

/// <summary>
/// admin page for the settings of the whole site: the VAT, the max booking length and the booking window
/// ! the VAT is the same setting as the one of the rates page, both pages save the same row
/// </summary>
public partial class GeneralSettings : ComponentBase
{
    // null while loading or when the load failed
    private GeneralSettingsRequest.Update? _model;
    private string? _snapshot;
    private string? _loadError;
    private IReadOnlyList<VatRateDto.Index> _vatRates = [];

    // feedback above the form after a save
    private string? _message;
    private bool _messageIsError;
    private bool _isSaving;

    // accommodation identification (CIN) card
    private readonly SiteSettingsRequest.UpdateCin _cinModel = new();
    private string _savedCin = string.Empty;
    private bool _cinLoaded;
    private bool _cinLoadFailed;
    private string? _cinMessage;
    private bool _cinMessageIsError;
    private bool _isSavingCin;

    [Inject] public required IRatePricingService RatePricingService { get; set; }
    [Inject] public required IVatRateService VatRateService { get; set; }
    [Inject] public required ISiteSettingsAdminService SiteSettingsAdminService { get; set; }
    [Inject] public required ILogger<GeneralSettings> Logger { get; set; }

    // the form differs from the saved settings
    private bool IsDirty =>
        (_model is not null && Snapshot(_model) != _snapshot)
        || (_cinLoaded && !_cinLoadFailed && !string.Equals(_cinModel.Cin, _savedCin, StringComparison.Ordinal));

    protected override async Task OnInitializedAsync()
    {
        var siteSettingsTask = SiteSettingsAdminService.GetAsync();

        try
        {
            var vatRates = VatRateService.GetIndexAsync();
            var settings = await RatePricingService.GetGeneralSettingsAsync();
            var vatResult = await vatRates;

            if (!settings.IsSuccess)
            {
                _loadError = "The general settings could not be loaded.";
                return;
            }

            // without the rates the select only shows the current pct, the page still works
            if (vatResult.IsSuccess)
                _vatRates = vatResult.Value.VatRates;

            SetModel(settings.Value);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            Logger.LogError(ex, "Could not load the general settings.");
            _loadError = "Could not contact the server to load the general settings. Please try again.";
            return;
        }

        await LoadCinAsync(siteSettingsTask);
    }

    private async Task LoadCinAsync(Task<Result<SiteSettingsDto>> siteSettingsTask)
    {
        try
        {
            var siteSettingsResult = await siteSettingsTask;
            _cinLoaded = true;

            if (!siteSettingsResult.IsSuccess)
            {
                _cinLoadFailed = true;
                _cinMessage = "CIN could not be loaded.";
                _cinMessageIsError = true;
                return;
            }

            _savedCin = siteSettingsResult.Value.Cin;
            _cinModel.Cin = siteSettingsResult.Value.Cin;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            Logger.LogError(ex, "Could not load the site CIN.");
            _cinLoaded = true;
            _cinLoadFailed = true;
            _cinMessage = "Could not contact the server to load the CIN. Please try again.";
            _cinMessageIsError = true;
        }
    }

    /// <summary>
    /// only called when the validator accepts the form
    /// </summary>
    private async Task SaveAsync()
    {
        _isSaving = true;
        _message = null;

        try
        {
            var result = await RatePricingService.UpdateGeneralSettingsAsync(_model!);
            if (!result.IsSuccess)
            {
                ShowMessage(FirstError(result, "The general settings could not be saved."), isError: true);
                return;
            }

            SetModel(result.Value);
            ShowMessage("General settings saved.", isError: false);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            Logger.LogError(ex, "Could not save the general settings.");
            ShowMessage("Could not contact the server to save the general settings. Please try again.", isError: true);
        }
        finally
        {
            _isSaving = false;
        }
    }

    private async Task SaveCinAsync()
    {
        _isSavingCin = true;
        _cinMessage = null;

        try
        {
            var result = await SiteSettingsAdminService.UpdateCinAsync(_cinModel);
            if (!result.IsSuccess)
            {
                _cinMessage = FirstError(result, "CIN could not be saved.");
                _cinMessageIsError = true;
                return;
            }

            _savedCin = result.Value.Cin;
            _cinModel.Cin = result.Value.Cin;
            _cinMessage = "CIN saved.";
            _cinMessageIsError = false;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            Logger.LogError(ex, "Could not save the site CIN.");
            _cinMessage = "Could not contact the server to save the CIN. Please try again.";
            _cinMessageIsError = true;
        }
        finally
        {
            _isSavingCin = false;
        }
    }

    private void SetModel(GeneralSettingsDto settings)
    {
        _model = new GeneralSettingsRequest.Update
        {
            IsVatEnabled = settings.IsVatEnabled,
            VatPercentage = VatRateOptions.Match(_vatRates, settings.VatPercentage),
            MaxBookingNights = settings.MaxBookingNights,
            BookingWindowMonths = settings.BookingWindowMonths,
        };
        _snapshot = Snapshot(_model);
    }

    private void ShowMessage(string message, bool isError)
    {
        _message = message;
        _messageIsError = isError;
    }

    // json of the form, compared to know if the admin changed something
    private static string Snapshot(GeneralSettingsRequest.Update model) => JsonSerializer.Serialize(model);

    /// <summary>
    /// message of the server, eg a VAT rate that does not exist anymore, or the fallback when there is none
    /// </summary>
    private static string FirstError(Ardalis.Result.IResult result, string fallback)
        => result.Errors.FirstOrDefault(error => !string.IsNullOrWhiteSpace(error))
           ?? result.ValidationErrors.Select(error => error.ErrorMessage).FirstOrDefault(message => !string.IsNullOrWhiteSpace(message))
           ?? fallback;
}
