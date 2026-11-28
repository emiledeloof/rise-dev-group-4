using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.RefundPolicies;

namespace Rise.Client.RefundPolicies;

/// <summary>
/// admin policies page, the refund rules a refundable rate picks in the rate forms
/// </summary>
public partial class Policies : ComponentBase
{
    private IReadOnlyList<RefundPolicyDto.Index>? _policies;
    private bool _loadFailed;

    // values of the open form, null when it is closed
    private RefundPolicyRequest.Form? _formModel;
    private string? _formError;
    private bool _isSaving;

    // policy waiting for the 2nd click on delete
    private int? _pendingDeleteId;
    private bool _isDeleting;

    [Inject] public required IRefundPolicyService RefundPolicyService { get; set; }
    [Inject] public required ToastService Toasts { get; set; }

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        var result = await RefundPolicyService.GetIndexAsync();
        _loadFailed = !result.IsSuccess;

        if (_loadFailed)
        {
            _policies = [];
            return;
        }

        _policies = result.Value.Policies.ToList();
    }

    private void OpenCreateForm()
    {
        _pendingDeleteId = null;
        _formError = null;
        // * the client rules by default, 100% up to 30 days, 50% up to 7 days
        _formModel = new RefundPolicyRequest.Create();
    }

    private void OpenEditForm(RefundPolicyDto.Index policy)
    {
        _pendingDeleteId = null;
        _formError = null;
        _formModel = new RefundPolicyRequest.Edit
        {
            Id = policy.Id,
            Name = policy.Name,
            FullRefundDays = policy.FullRefundDays,
            PartialRefundDays = policy.PartialRefundDays,
            PartialRefundPercent = policy.PartialRefundPercent,
        };
    }

    private void CloseForm()
    {
        _formModel = null;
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
                RefundPolicyRequest.Edit edit => await RefundPolicyService.EditAsync(edit),
                RefundPolicyRequest.Create create => await RefundPolicyService.CreateAsync(create),
                _ => throw new InvalidOperationException("The form has no model."),
            };

            // form stays open so the admin can fix eg a duplicate name
            if (result.Status != ResultStatus.Ok)
            {
                _formError = result.FirstError("The policy could not be saved.");
                return;
            }

            var savedName = _formModel.Name.Trim();
            var isEdit = _formModel is RefundPolicyRequest.Edit;

            CloseForm();
            await LoadAsync();

            Toasts.Success(isEdit ? $"Policy '{savedName}' was updated." : $"Policy '{savedName}' was created.");
        }
        finally
        {
            _isSaving = false;
        }
    }

    private void AskDelete(RefundPolicyDto.Index policy)
    {
        CloseForm();
        _pendingDeleteId = policy.Id;
    }

    private void CancelDelete() => _pendingDeleteId = null;

    private async Task DeleteAsync(RefundPolicyDto.Index policy)
    {
        _isDeleting = true;

        try
        {
            var result = await RefundPolicyService.DeleteAsync(policy.Id);
            _pendingDeleteId = null;

            // ! eg Conflict when a rate started using it since the page was loaded
            if (!result.IsSuccess)
            {
                Toasts.Error(result.FirstError("The policy could not be deleted."));
                await LoadAsync();
                return;
            }

            await LoadAsync();
            Toasts.Success($"Policy '{policy.Name}' was deleted.");
        }
        finally
        {
            _isDeleting = false;
        }
    }

    private static string FormatUsage(int rateCount) => rateCount switch
    {
        0 => "Not in use",
        1 => "1 rate",
        _ => $"{rateCount} rates",
    };
}
