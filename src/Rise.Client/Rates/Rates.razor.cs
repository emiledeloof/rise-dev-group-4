using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Client.VatRates;
using Rise.Shared.Common;
using Rise.Shared.ExtraServices;
using Rise.Shared.RatePricing;
using Rise.Shared.RefundPolicies;
using Rise.Shared.Settings;
using Rise.Shared.Rates;
using Rise.Shared.Rooms;
using Rise.Shared.RoomTypes;
using Rise.Shared.VatRates;

namespace Rise.Client.Rates;

public partial class Rates : ComponentBase
{
    private const int PageSize = 10;

    private IEnumerable<RateDto.Index>? _rates;
    private string? _errorMessage;
    private int _currentPage = 1;
    private int _totalCount;

    //drop down filters
    private string? _selectedRoomName;
    private string? _selectedPolicy;
    private string? _selectedDate;
    private IEnumerable<string> _roomNames = [];
    private IEnumerable<string> _policies = [];
    private IEnumerable<string> _dateRanges = [];

    //create new rate
    private bool _isCreateOpen;
    private bool _isCreating;
    private string? _createErrorMessage;
    private IEnumerable<string> _createRoomNames = [];
    private RateRequest.Create _createModel = NewRateModel();
    private readonly HashSet<int> _createSelectedServiceIds = [];

    // edit a rate, values of the open form, null when no rate is being edited
    private RatePricingRequest.Edit? _editModel;
    private readonly HashSet<int> _editSelectedServiceIds = [];

    // policies of the admin policies page, a refundable rate picks one of them
    private IReadOnlyList<RefundPolicyDto.Index> _refundPolicies = [];

    // extra services available for packages
    private IEnumerable<ExtraServiceDto.Index> _availableExtraServices = [];

    private IEnumerable<ExtraServiceDto.Index> CreateAvailableServices
        => _availableExtraServices.Where(s => s.IsActive);

    private IEnumerable<ExtraServiceDto.Index> EditAvailableServices
    {
        get
        {
            var services = _availableExtraServices
                .Where(s => s.IsActive || (_originalRate?.IncludedServices?.Any(i => i.Id == s.Id) == true))
                .ToList();

            if (_originalRate?.IncludedServices is not null)
            {
                foreach (var inc in _originalRate.IncludedServices)
                {
                    if (!services.Any(s => s.Id == inc.Id))
                    {
                        services.Add(new ExtraServiceDto.Index
                        {
                            Id = inc.Id,
                            Name = inc.Name,
                            Price = inc.Price,
                            Cadence = ChargeCadence.PerNight,
                            IsPerPerson = false,
                            IsActive = false
                        });
                    }
                }
            }

            return services;
        }
    }

    // the rate as it was when edit was clicked, compared on save to know what changed
    private RateDto.Index? _originalRate;

    // shown in the form when the api refused or failed the save
    private string? _saveErrorMessage;
    private bool _isSettingsOpen;
    private bool _isSavingSettings;
    private bool _settingsLoaded;
    private string? _settingsLoadErrorMessage;
    private string? _settingsErrorMessage;
    private GeneralSettingsDto? _generalSettings;
    private GeneralSettingsRequest.Update _generalSettingsModel = new();
    private IReadOnlyList<VatRateDto.Index> _vatRates = [];

    private int TotalPages => _totalCount == 0 ? 1 : (int)Math.Ceiling(_totalCount / (double)PageSize);

    private bool IsVatApplied => _generalSettings is { IsVatEnabled: true, VatPercentage: > 0m };

    [Inject] public required IRateService RateService { get; set; }

    // ! the admin room type list, not the guest room list, so a type closed for sale can still get its rates before it opens
    [Inject] public required IRoomTypeService RoomTypeService { get; set; }

    /// <summary>
    /// saves the edit form, same api as before the merge of the rate pricing page
    /// </summary>
    [Inject] public required IRatePricingService RatePricingService { get; set; }

    [Inject] public required IExtraServiceService ExtraServiceService { get; set; }

    [Inject] public required IVatRateService VatRateService { get; set; }

    [Inject] public required IRefundPolicyService RefundPolicyService { get; set; }

    [Inject] public required ILogger<Rates> Logger { get; set; }

    /// <summary>
    /// feedback after a save or a status change
    /// </summary>
    [Inject] public required ToastService Toasts { get; set; }

    protected override async Task OnInitializedAsync()
        => await Task.WhenAll(LoadPageAsync(), LoadGeneralSettingsAsync(), LoadExtraServicesAsync(), LoadVatRatesAsync(), LoadRefundPoliciesAsync());

    private async Task LoadVatRatesAsync()
    {
        try
        {
            var result = await VatRateService.GetIndexAsync();
            if (result.IsSuccess)
            {
                _vatRates = result.Value.VatRates;
            }
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Could not load the VAT rates for the general settings.");
        }
    }

    /// <summary>
    /// the policies the rate forms offer, a failure only hides the list, the rest of the page still works
    /// </summary>
    private async Task LoadRefundPoliciesAsync()
    {
        try
        {
            var result = await RefundPolicyService.GetIndexAsync();
            if (result.IsSuccess)
                _refundPolicies = result.Value.Policies.ToList();
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Could not load the refund policies for the rate forms.");
        }
    }

    private async Task LoadExtraServicesAsync()
    {
        try
        {
            var result = await ExtraServiceService.GetIndexAsync();
            if (result.IsSuccess && result.Value?.Services is not null)
            {
                _availableExtraServices = result.Value.Services;
            }
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Could not load extra services for rate packages.");
        }
    }

    private async Task LoadGeneralSettingsAsync()
    {
        _settingsLoadErrorMessage = null;
        try
        {
            var result = await RatePricingService.GetGeneralSettingsAsync();
            if (!result.IsSuccess)
            {
                _settingsLoadErrorMessage = GetErrorMessage(result, "General settings could not be loaded.");
                return;
            }

            _generalSettings = result.Value;
            _generalSettingsModel = new GeneralSettingsRequest.Update
            {
                IsVatEnabled = result.Value.IsVatEnabled,
                VatPercentage = result.Value.VatPercentage,
                // ! edited on the general settings page, sent back unchanged so saving the VAT here keeps them
                MaxBookingNights = result.Value.MaxBookingNights,
                BookingWindowMonths = result.Value.BookingWindowMonths,
            };
        }
        catch (HttpRequestException ex)
        {
            Logger.LogError(ex, "Could not load general settings.");
            _settingsLoadErrorMessage = "Could not contact the server to load general settings. Please try again.";
        }
        catch (JsonException ex)
        {
            Logger.LogError(ex, "The general-settings response could not be read.");
            _settingsLoadErrorMessage = "The server returned unreadable general settings. Please try again.";
        }
        finally
        {
            _settingsLoaded = true;
        }
    }

    private void ToggleSettingsForm()
    {
        if (_isSettingsOpen)
        {
            CloseSettingsForm();
            return;
        }

        _isCreateOpen = false;
        _editModel = null;
        _settingsErrorMessage = null;
        _generalSettingsModel = new GeneralSettingsRequest.Update
        {
            IsVatEnabled = _generalSettings!.IsVatEnabled,
            VatPercentage = VatRateOptions.Match(_vatRates, _generalSettings.VatPercentage),
            MaxBookingNights = _generalSettings.MaxBookingNights,
            BookingWindowMonths = _generalSettings.BookingWindowMonths,
        };
        _isSettingsOpen = true;
    }

    private void CloseSettingsForm()
    {
        _isSettingsOpen = false;
        _settingsErrorMessage = null;
    }

    private async Task SaveGeneralSettingsAsync()
    {
        _isSavingSettings = true;
        _settingsErrorMessage = null;
        try
        {
            var result = await RatePricingService.UpdateGeneralSettingsAsync(_generalSettingsModel);
            if (!result.IsSuccess)
            {
                _settingsErrorMessage = GetErrorMessage(result, "General settings could not be saved.");
                return;
            }

            _generalSettings = result.Value;
            _isSettingsOpen = false;
            Toasts.Success("General settings saved.");
        }
        catch (HttpRequestException ex)
        {
            Logger.LogError(ex, "Could not save general settings.");
            _settingsErrorMessage = "Could not contact the server to save general settings. Please try again.";
        }
        catch (JsonException ex)
        {
            Logger.LogError(ex, "The general-settings response could not be read after saving.");
            _settingsErrorMessage = "The server returned an unreadable response. Please try again.";
        }
        finally
        {
            _isSavingSettings = false;
        }
    }

    // one entry per language other than english, so each input has an object to write to, a copy so typing doesnt change the table
    private static Dictionary<string, RateDto.Texts> RateTranslations(IReadOnlyDictionary<string, RateDto.Texts>? existing)
        => Languages.Supported
            .Where(language => language != Languages.Default)
            .ToDictionary(language => language, language => existing?.GetValueOrDefault(language) is { } texts
                ? new RateDto.Texts { Name = texts.Name, Description = texts.Description }
                : new RateDto.Texts());

    private static RateRequest.Create NewRateModel() => new()
    {
        Name = string.Empty,
        RoomName = string.Empty,
        Description = string.Empty,
        Translations = RateTranslations(null),
        PricePerNight = 0,
    };

    private string CreateRateHeading
    {
        get
        {
            var name = _createModel.Name.Trim();
            var policy = _createModel.Description?.Trim();

            if (string.IsNullOrWhiteSpace(name))
                return "New rate";

            return string.IsNullOrWhiteSpace(policy)
                ? name
                : $"{name} · {policy}";
        }
    }

    private async Task LoadPageAsync()
    {
        _rates = null; // show loading state
        _errorMessage = null;

        var selectedRange = ParseDateRange(_selectedDate);
        var request = new RateRequest.Index
        {
            Skip = (_currentPage - 1) * PageSize,
            Take = PageSize,
            OrderDescending = true,
            RoomName = _selectedRoomName,
            Policy = _selectedPolicy,
            StartDate = selectedRange.StartDate,
            EndDate = selectedRange.EndDate,
            FilterByDateRange = !string.IsNullOrEmpty(_selectedDate)
        };

        var result = await RateService.GetIndexAsync(request);

        if (!result.IsSuccess)
        {
            _errorMessage = "The rates could not be loaded.";
            _rates = [];
            return;
        }

        _rates = result.Value.Rates;
        _totalCount = result.Value.TotalCount;
        _roomNames = result.Value.RoomNames;
        _policies = result.Value.Policies;
        _dateRanges = result.Value.DateRanges;
    }

    private async Task PreviousPageAsync()
    {
        if (_currentPage > 1)
        {
            _currentPage--;
            await LoadPageAsync();
        }
    }

    private async Task NextPageAsync()
    {
        if (_currentPage < TotalPages)
        {
            _currentPage++;
            await LoadPageAsync();
        }
    }

    private async Task GoToPageAsync(int page)
    {
        if (page != _currentPage && page >= 1 && page <= TotalPages)
        {
            _currentPage = page;
            await LoadPageAsync();
        }
    }

    private async Task ApplyFiltersAsync()
    {
        _currentPage = 1;
        await LoadPageAsync();
    }

    private async Task OpenCreateFormAsync()
    {
        // * one form at a time, opening create closes edit
        _editModel = null;
        _isSettingsOpen = false;
        _createModel = NewRateModel();
        _createSelectedServiceIds.Clear();
        _createErrorMessage = null;
        _isCreateOpen = true;

        if (!_availableExtraServices.Any())
        {
            await LoadExtraServicesAsync();
        }

        // * a policy made on the policies page in another tab shows up without a reload
        await LoadRefundPoliciesAsync();

        try
        {
            // the rates belong to a room type, so only the names of the types, not the public room cards with photos and prices
            var result = await RoomTypeService.GetIndexAsync();
            if (!result.IsSuccess)
            {
                _createErrorMessage = GetErrorMessage(result, "Room types could not be loaded.");
                return;
            }

            _createRoomNames = result.Value.RoomTypes
                .Select(roomType => roomType.Name)
                .OrderBy(name => name)
                .ToList();
        }
        catch (HttpRequestException ex)
        {
            Logger.LogError(ex, "Could not load room types for rate creation.");
            _createErrorMessage = "Could not contact the server to load room types. Please try again.";
        }
        catch (JsonException ex)
        {
            Logger.LogError(ex, "The room type list response could not be read for rate creation.");
            _createErrorMessage = "The server returned an unreadable room type list. Please try again.";
        }
    }

    private void CloseCreateForm()
    {
        _isCreateOpen = false;
        _isSettingsOpen = false;
        _createErrorMessage = null;
    }

    private async Task CreateRateAsync()
    {
        _isCreating = true;
        _createErrorMessage = null;
        _createModel.IncludedServiceIds = _createSelectedServiceIds.ToList();

        try
        {
            var result = await RateService.CreateAsync(_createModel);
            if (!result.IsSuccess)
            {
                _createErrorMessage = GetErrorMessage(result, "The rate could not be created.");
                return;
            }

            Toasts.Success($"Rate '{_createModel.Name.Trim()}' created.");
            _selectedRoomName = null;
            _selectedPolicy = null;
            _currentPage = 1;
            CloseCreateForm();
            await LoadPageAsync();
        }
        catch (HttpRequestException ex)
        {
            Logger.LogError(ex, "Could not send the create-rate request.");
            _createErrorMessage = "Could not contact the server to create the rate. Please try again.";
        }
        catch (JsonException ex)
        {
            Logger.LogError(ex, "The create-rate response could not be read.");
            _createErrorMessage = "The server returned an unreadable response. Please try again.";
        }
        finally
        {
            _isCreating = false;
        }
    }

    /// <summary>
    /// opens the edit form for one rate, prefilled with its current values
    /// </summary>
    private void StartEdit(RateDto.Index rate)
    {
        // msgs of a previous save dont belong to this edit, one form at a time
        _saveErrorMessage = null;
        _isCreateOpen = false;
        _isSettingsOpen = false;

        // kept to compare with the form on save
        _originalRate = rate;

        _editSelectedServiceIds.Clear();
        if (rate.IncludedServices is not null)
        {
            foreach (var service in rate.IncludedServices)
            {
                _editSelectedServiceIds.Add(service.Id);
            }
        }

        if (!_availableExtraServices.Any())
        {
            _ = LoadExtraServicesAsync();
        }

        // * a copy, typing in the form doesnt change the table before the save
        _editModel = new RatePricingRequest.Edit
        {
            RateId = rate.Id,
            PricePerNight = rate.PricePerNight,
            IsActive = rate.IsActive,
            MinNights = rate.MinNights,
            IsRefundable = rate.IsRefundable,
            RefundPolicyId = rate.RefundPolicyId,
            StartDate = rate.StartDate,
            EndDate = rate.EndDate,
            IncludedServiceIds = _editSelectedServiceIds.ToList(),
            Translations = RateTranslations(rate.Translations),
        };
    }

    private void ClearEditDates()
    {
        if (_editModel is null)
            return;

        _editModel.StartDate = null;
        _editModel.EndDate = null;
    }

    private void ClearCreateDates()
    {
        _createModel.StartDate = null;
        _createModel.EndDate = null;
    }

    /// <summary>
    /// closes the edit form without saving
    /// </summary>
    private void CancelEdit()
    {
        _editModel = null;
    }

    /// <summary>
    /// sends the edit form to the api, only called when the validator accepts it
    /// </summary>
    private async Task SaveEditAsync()
    {
        _editModel!.IsActive = _originalRate!.IsActive;
        _editModel!.IncludedServiceIds = _editSelectedServiceIds.ToList();
        var result = await RatePricingService.EditAsync(_editModel!);

        // form stays open so the admin can retry without typing again
        if (!result.IsSuccess)
        {
            _saveErrorMessage = "The changes could not be saved. Please try again.";
            return;
        }

        // ! compared before closing the form, _editModel is null after
        // local copies so the null checks are done once
        var edit = _editModel!;
        var original = _originalRate!;

        var priceChanged = edit.PricePerNight != original.PricePerNight;
        var activeChanged = edit.IsActive != original.IsActive;
        var minNightsChanged = edit.MinNights != original.MinNights;
        var datesChanged = edit.StartDate != original.StartDate || edit.EndDate != original.EndDate;
        // refundable or not, the checkbox
        var refundableChanged = edit.IsRefundable != original.IsRefundable;

        // ! the policy only counts for a refundable rate, the service ignores it otherwise
        var policyChanged = edit.IsRefundable && original.IsRefundable
            && edit.RefundPolicyId != original.RefundPolicyId;

        var originalServiceIds = original.IncludedServices?.Select(s => s.Id).ToHashSet() ?? [];
        var servicesChanged = !_editSelectedServiceIds.SetEquals(originalServiceIds);

        // * one msg for every combination, eg saved price and partial refund
        var changes = new List<string>();
        if (priceChanged) changes.Add("price");
        if (activeChanged) changes.Add(edit.IsActive ? "activated rate" : "deactivated rate");
        if (minNightsChanged) changes.Add("minimum nights");
        if (datesChanged) changes.Add("availability dates");
        if (refundableChanged) changes.Add(edit.IsRefundable ? "cancellation policy (refundable)" : "cancellation policy (non-refundable)");
        if (policyChanged) changes.Add("refund policy");
        if (servicesChanged) changes.Add("included services");

        // close the form and reload so the table shows the saved values, the page and filters stay
        _editModel = null;
        await LoadPageAsync();

        Toasts.Success(changes.Count == 0
            ? "Nothing was changed."
            : $"Saved: {JoinWithAnd(changes)}.");
    }

    private bool IsCreateServiceSelected(int serviceId) => _createSelectedServiceIds.Contains(serviceId);

    private void ToggleCreateService(int serviceId, ChangeEventArgs args)
    {
        if (args.Value is true or "true")
            _createSelectedServiceIds.Add(serviceId);
        else
            _createSelectedServiceIds.Remove(serviceId);
    }

    private bool IsEditServiceSelected(int serviceId) => _editSelectedServiceIds.Contains(serviceId);

    private void ToggleEditService(int serviceId, ChangeEventArgs args)
    {
        if (args.Value is true or "true")
            _editSelectedServiceIds.Add(serviceId);
        else
            _editSelectedServiceIds.Remove(serviceId);
    }

    private async Task SetRateActiveAsync(RateDto.Index rate, bool isActive)
    {
        try
        {
            var result = await RatePricingService.EditAsync(new RatePricingRequest.Edit
            {
                RateId = rate.Id,
                PricePerNight = rate.PricePerNight,
                IsActive = isActive,
                MinNights = rate.MinNights,
                StartDate = rate.StartDate,
                EndDate = rate.EndDate,
                IsRefundable = rate.IsRefundable,
                RefundPolicyId = rate.RefundPolicyId,
                IncludedServiceIds = rate.IncludedServices?.Select(s => s.Id).ToList()
            });

            var success = isActive ? $"Rate '{rate.Name}' activated." : $"Rate '{rate.Name}' deactivated.";
            if (!Toasts.FromResult(result, success, "The rate status could not be updated. Please try again."))
                return;

            rate.IsActive = isActive;
        }
        catch (HttpRequestException ex)
        {
            Logger.LogError(ex, "Could not update active status for rate {RateId}.", rate.Id);
            Toasts.Error("Could not contact the server to update the rate status. Please try again.");
        }
        catch (JsonException ex)
        {
            Logger.LogError(ex, "The active-status response could not be read for rate {RateId}.", rate.Id);
            Toasts.Error("The server returned an unreadable response. Please try again.");
        }
    }

    /// <summary>
    /// text of the policy for the table, eg Flexible · 100% up to 30 days, 50% up to 7 days
    /// </summary>
    private static string FormatPolicy(RateDto.Index rate)
        => rate.IsRefundable
            ? $"{rate.RefundPolicyName} · 100% up to {rate.FullRefundDays} days, {rate.PartialRefundPercent}% up to {rate.PartialRefundDays} days"
            : RatePolicies.NonRefundable;

    /// <summary>
    /// rules of one policy in the picker of the rate forms
    /// </summary>
    private static string FormatRules(RefundPolicyDto.Index policy)
        => $"100% up to {policy.FullRefundDays} days, {policy.PartialRefundPercent}% up to {policy.PartialRefundDays} days before arrival";

    /// <summary>
    /// joins the words with commas and a last and, eg price, minimum nights and cancellation policy
    /// </summary>
    private static string JoinWithAnd(List<string> words)
        => words.Count == 1
            ? words[0]
            : $"{string.Join(", ", words.SkipLast(1))} and {words[^1]}";

    private static string GetErrorMessage(Ardalis.Result.IResult result, string fallback)
    {
        var messages = result.ValidationErrors.Select(error => error.ErrorMessage)
            .Concat(result.Errors)
            .Where(message => !string.IsNullOrWhiteSpace(message))
            .Distinct()
            .ToList();

        return messages.Count == 0 ? fallback : string.Join(" ", messages);
    }

    private static string FormatPrice(decimal price)
        => $"€{price.ToString("0.00", CultureInfo.InvariantCulture)}";

    private string FormatPriceIncludingVat(decimal price)
        => FormatPrice(price * (1m + _generalSettings!.VatPercentage / 100m));

    private static string FormatPercentage(decimal percentage)
        => $"{percentage.ToString("0.##", CultureInfo.InvariantCulture)}%";


    private static string FormatDate(DateOnly date)
        => date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

    private static string FormatDateRange(DateOnly? startDate, DateOnly? endDate)
        => (startDate, endDate) switch
        {
            (null, null) => "Any dates",
            (null, not null) => $"{FormatDate(endDate.Value)}",
            (not null, null) => $"{FormatDate(startDate.Value)}",
            _ => $"{FormatDate(startDate!.Value)} - {FormatDate(endDate!.Value)}",
        };

    private static string FormatDateRangeOption(string value)
    {
        var (startDate, endDate) = ParseDateRange(value);
        return FormatDateRange(startDate, endDate);
    }

    private static (DateOnly? StartDate, DateOnly? EndDate) ParseDateRange(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return (null, null);

        var dates = value.Split(" - ", StringSplitOptions.None);
        return (
            string.IsNullOrEmpty(dates[0])
                ? null
                : DateOnly.ParseExact(dates[0], "yyyy-MM-dd", CultureInfo.InvariantCulture),
            string.IsNullOrEmpty(dates[1])
                ? null
                : DateOnly.ParseExact(dates[1], "yyyy-MM-dd", CultureInfo.InvariantCulture));
    }
}
