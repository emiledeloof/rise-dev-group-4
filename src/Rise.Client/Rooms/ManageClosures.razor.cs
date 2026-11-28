using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Rise.Client.Common;
using Rise.Shared.Rooms;

namespace Rise.Client.Rooms;

public partial class ManageClosures : ComponentBase
{
    private IReadOnlyList<RoomClosureDto.Index>? _closures;
    private IReadOnlyList<RoomAdminDto.Index> _rooms = [];

    private string? _loadError;
    private bool _isFormOpen;
    private RoomClosureRequest.Create _createModel = NewModel();
    private EditContext _editContext = new(NewModel());
    private string? _formError;
    private bool _isSaving;

    private int? _pendingDeleteId;
    private int? _pendingActionId;

    [Inject] public required IRoomClosureService RoomClosureService { get; set; }
    [Inject] public required IRoomAdminService RoomAdminService { get; set; }
    [Inject] public required ToastService Toasts { get; set; }

    protected override async Task OnInitializedAsync()
    {
        await LoadClosuresAsync();

        var roomsResult = await RoomAdminService.GetIndexAsync();
        if (!roomsResult.IsSuccess)
        {
            _loadError = "The rooms could not be loaded.";
            return;
        }

        _rooms = roomsResult.Value;
    }

    private async Task LoadClosuresAsync()
    {
        _loadError = null;
        var result = await RoomClosureService.GetIndexAsync();
        if (!result.IsSuccess)
        {
            _loadError = "The closures could not be loaded.";
            _closures = [];
            return;
        }

        _closures = result.Value;
    }

    private static RoomClosureRequest.Create NewModel()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        return new RoomClosureRequest.Create
        {
            RoomId = 0,
            From = today,
            To = today,
        };
    }

    private void OpenForm()
    {
        _createModel = NewModel();
        _editContext = new EditContext(_createModel);
        _editContext.OnFieldChanged += ClearApiFeedback;
        _formError = null;
        _isFormOpen = true;
    }

    private void ClearApiFeedback(object? sender, FieldChangedEventArgs e)
    {
        _formError = null;
    }

    private void CloseForm()
    {
        _isFormOpen = false;
        _createModel = NewModel();
        _editContext = new EditContext(_createModel);
        _formError = null;
    }

    private async Task CreateAsync()
    {
        _isSaving = true;
        _formError = null;

        var result = await RoomClosureService.CreateAsync(_createModel);
        _isSaving = false;

        if (!result.IsSuccess)
        {
            _formError = result.FirstError("Could not create the closure.");
            return;
        }

        CloseForm();
        Toasts.Success("Closure created successfully.");
        await LoadClosuresAsync();
    }

    private void AskDelete(RoomClosureDto.Index closure)
    {
        _pendingDeleteId = closure.Id;
    }

    private void CancelDelete()
    {
        _pendingDeleteId = null;
    }

    private async Task DeleteAsync(RoomClosureDto.Index closure)
    {
        _pendingActionId = closure.Id;
        _pendingDeleteId = null;

        var result = await RoomClosureService.DeleteAsync(closure.Id);
        _pendingActionId = null;

        if (!Toasts.FromResult(result, "Closure deleted successfully.", "Could not delete the closure."))
            return;

        await LoadClosuresAsync();
    }

    private async Task ToggleActiveAsync(RoomClosureDto.Index closure)
    {
        _pendingActionId = closure.Id;

        var result = closure.IsActive
            ? await RoomClosureService.DeactivateAsync(closure.Id)
            : await RoomClosureService.ActivateAsync(closure.Id);

        _pendingActionId = null;

        if (!result.IsSuccess)
        {
            Toasts.Error(result.FirstError("Could not change the closure."));
            return;
        }

        await LoadClosuresAsync();
    }
}
