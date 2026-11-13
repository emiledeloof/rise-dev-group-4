using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Rise.Shared.PromotionCodes;

namespace Rise.Client.PromotionCodes;

public partial class PromotionCodes : ComponentBase
{
    [Inject]
    public required IPromotionCodeService PromotionCodeService { get; set; }

    private List<PromotionCodeDto.Index>? _promotionCodes;
    private string? _loadErrorMessage;
    private bool IsCreateFormOpen { get; set; }
    private PromotionCodeRequest.Create _model = NewModel();
    private EditContext _editContext = new(NewModel());
    private string? _errorMessage;
    private string? _successMessage;
    private bool _isSaving;

    private static PromotionCodeRequest.Create NewModel() => new();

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
        _successMessage = null;
        if (IsCreateFormOpen)
        {
            CloseCreateForm();
            return;
        }

        OpenCreateForm();
    }

    private void OpenCreateForm()
    {
        _model = NewModel();
        _editContext = new EditContext(_model);
        _editContext.OnFieldChanged += ClearApiFeedback;
        _errorMessage = null;
        _successMessage = null;
        IsCreateFormOpen = true;
    }

    private void ClearApiFeedback(object? sender, FieldChangedEventArgs e)
    {
        _errorMessage = null;
    }

    private void CloseCreateForm()
    {
        IsCreateFormOpen = false;
        _model = NewModel();
        _editContext = new EditContext(_model);
        _errorMessage = null;
    }

    private async Task SavePromotionCode()
    {
        if (_isSaving)
            return;

        _isSaving = true;
        _errorMessage = null;

        try
        {
            var result = await PromotionCodeService.CreateAsync(_model);

            if (result.IsSuccess)
            {
                var createdCode = _model.Code;
                CloseCreateForm();
                _successMessage = $"Promotion code '{createdCode}' created successfully.";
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
                : "The server could not save the promotion code, please try again.";
        }
        finally
        {
            _isSaving = false;
        }
    }
}
