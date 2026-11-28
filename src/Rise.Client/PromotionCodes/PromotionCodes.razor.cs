using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.PromotionCodes;

namespace Rise.Client.PromotionCodes;

public partial class PromotionCodes : ComponentBase
{
    [Inject]
    public required IPromotionCodeService PromotionCodeService { get; set; }

    [Inject]
    public required ToastService Toasts { get; set; }

    private List<PromotionCodeDto.Index>? _promotionCodes;
    private string? _loadErrorMessage;
    private PromotionCodeRequest.Form? _formModel;
    private string? _errorMessage;
    private bool _isSaving;
    private readonly HashSet<int> _pendingStatusChanges = [];
    private int _switchVersion;

    protected override async Task OnInitializedAsync()
    {
        await LoadPromotionCodesAsync();
    }

    private async Task LoadPromotionCodesAsync()
    {
        _loadErrorMessage = null;
        var result = await PromotionCodeService.GetIndexAsync();
        if (result.IsSuccess)
        {
            _promotionCodes = result.Value.PromotionCodes.ToList();
        }
        else
        {
            _loadErrorMessage = "The promotion codes could not be loaded.";
            _promotionCodes = [];
        }
    }

    private void ToggleCreateForm()
    {
        if (_formModel is PromotionCodeRequest.Create)
        {
            CloseForm();
            return;
        }

        OpenCreateForm();
    }

    private void OpenCreateForm()
    {
        _formModel = new PromotionCodeRequest.Create();
        _errorMessage = null;
    }

    private void OpenEditForm(PromotionCodeDto.Index promo)
    {
        _formModel = new PromotionCodeRequest.Edit
        {
            Id = promo.Id,
            Code = promo.Code,
            DiscountType = promo.DiscountType,
            Value = promo.Value,
            ValidFrom = promo.ValidFrom,
            ValidTo = promo.ValidTo,
            EmailRestriction = promo.EmailRestriction,
            AppliesTo = promo.AppliesTo,
            IsActive = promo.IsActive,
        };
        _errorMessage = null;
    }

    private void CloseForm()
    {
        _formModel = null;
        _errorMessage = null;
    }

    private async Task SavePromotionCode()
    {
        if (_isSaving || _formModel is null)
            return;

        _isSaving = true;
        _errorMessage = null;

        try
        {
            var isEdit = _formModel is PromotionCodeRequest.Edit;
            var targetCode = _formModel.Code;

            Ardalis.Result.IResult result = _formModel switch
            {
                PromotionCodeRequest.Edit edit => await PromotionCodeService.EditAsync(edit),
                PromotionCodeRequest.Create create => await PromotionCodeService.CreateAsync(create),
                _ => throw new InvalidOperationException("Unknown form model.")
            };

            if (result.Status == ResultStatus.Ok)
            {
                CloseForm();
                Toasts.Success(isEdit
                    ? $"Promotion code '{targetCode}' updated successfully."
                    : $"Promotion code '{targetCode}' created successfully.");
                await LoadPromotionCodesAsync();
                return;
            }

            var messages = result.ValidationErrors.Select(e => e.ErrorMessage)
                .Concat(result.Errors)
                .Where(msg => !string.IsNullOrWhiteSpace(msg))
                .Distinct()
                .ToList();

            _errorMessage = messages.Count > 0
                ? string.Join(" ", messages)
                : (isEdit
                    ? "The server could not update the promotion code, please try again."
                    : "The server could not save the promotion code, please try again.");
        }
        finally
        {
            _isSaving = false;
        }
    }

    private bool IsSwitchDisabled(int id)
        => _pendingStatusChanges.Contains(id) || (_formModel is PromotionCodeRequest.Edit edit && edit.Id == id);

    private async Task SetPromotionCodeActiveAsync(PromotionCodeDto.Index promo, ChangeEventArgs args)
    {
        var targetActive = args.Value is bool b && b;
        if (promo.IsActive == targetActive)
            return;

        if (!_pendingStatusChanges.Add(promo.Id))
            return;

        _errorMessage = null;

        try
        {
            var result = targetActive
                ? await PromotionCodeService.ActivateAsync(promo.Id)
                : await PromotionCodeService.DeactivateAsync(promo.Id);

            if (!result.IsSuccess)
            {
                _switchVersion++;
                Toasts.Error(result.FirstError("The promotion code status could not be changed."));
                return;
            }

            promo.IsActive = targetActive;
            if (_formModel is PromotionCodeRequest.Edit edit && edit.Id == promo.Id)
            {
                edit.IsActive = targetActive;
            }

            Toasts.Success(targetActive
                ? $"Promotion code '{promo.Code}' activated."
                : $"Promotion code '{promo.Code}' deactivated.");
        }
        catch (Exception)
        {
            _switchVersion++;
            Toasts.Error("An unexpected error occurred while updating the promotion code.");
        }
        finally
        {
            _pendingStatusChanges.Remove(promo.Id);
        }
    }
}
