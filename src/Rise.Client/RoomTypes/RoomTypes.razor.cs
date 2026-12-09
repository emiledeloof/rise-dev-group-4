using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Client.Components;
using Rise.Shared.Amenities;
using Rise.Shared.Common;
using Rise.Shared.RoomTypes;

namespace Rise.Client.RoomTypes;

/// <summary>
/// admin page to create, edit and delete the room types, with their amenities and bed configuration
/// </summary>
public partial class RoomTypes : ComponentBase
{
    // null while loading
    private IReadOnlyList<RoomTypeDto.Index>? _roomTypes;
    private bool _loadFailed;

    // the catalogue of amenities, active and inactive, empty when it could not be loaded
    private IReadOnlyList<AmenityDto.Admin> _amenities = [];

    // create or edit model, null when the form is closed
    private RoomTypeRequest.Form? _formModel;
    private string? _formSnapshot;
    private string? _formError;
    private bool _isSaving;

    private UnsavedChangesGuard _guard = default!;

    /// <summary>
    /// reads and saves the room types through the api
    /// </summary>
    [Inject] public required IRoomTypeService RoomTypeService { get; set; }

    /// <summary>
    /// reads the amenities the admin can tick
    /// </summary>
    [Inject] public required IAmenityService AmenityService { get; set; }

    /// <summary>
    /// feedback after a save, a delete or a status change
    /// </summary>
    [Inject] public required ToastService Toasts { get; set; }

    // the form differs from what it was when it opened
    private bool IsDirty => _formModel is not null && Snapshot(_formModel) != _formSnapshot;

    // only the active amenities can be ticked, the inactive ones are hidden from the guests anyway
    private IReadOnlyList<AmenityDto.Admin> ActiveAmenities => _amenities.Where(a => a.IsActive).ToList();

    // inactive amenities still assigned to the open type, kept by the server when saving
    private IReadOnlyList<string> InactiveAssignedNames => _formModel is null
        ? []
        : _amenities.Where(a => !a.IsActive && _formModel.AmenityIds.Contains(a.Id)).Select(NameOf).ToList();

    /// <summary>
    /// loads the table and the amenities when the page opens
    /// </summary>
    protected override async Task OnInitializedAsync()
    {
        await LoadAsync();

        var amenities = await AmenityService.GetIndexAsync();
        if (amenities.IsSuccess)
            _amenities = amenities.Value.Amenities;
    }

    private async Task LoadAsync()
    {
        var result = await RoomTypeService.GetIndexAsync();
        _loadFailed = !result.IsSuccess;

        if (_loadFailed)
        {
            _roomTypes = [];
            return;
        }

        _roomTypes = result.Value.RoomTypes;
    }

    private Task OpenCreateFormAsync()
        => OpenFormAsync(() => Task.FromResult<RoomTypeRequest.Form?>(new RoomTypeRequest.Create { BedConfigurations = EmptyTexts(), Translations = EmptyTranslations() }));

    private Task OpenEditFormAsync(RoomTypeDto.Index roomType)
        => OpenFormAsync(async () =>
        {
            // the list has no amenities and beds, the edit form asks for them
            var result = await RoomTypeService.GetForEditAsync(roomType.Id);
            if (!result.IsSuccess)
            {
                Toasts.Error(result.FirstError("The room type could not be loaded."));
                return null;
            }

            // * a copy, typing in the form does not change the table before the save
            var edit = result.Value;
            var beds = EmptyTexts();
            foreach (var (language, bed) in edit.BedConfigurations)
                beds[language] = bed;
            var translations = EmptyTranslations();
            foreach (var (language, texts) in edit.Translations)
                translations[language] = texts;

            return new RoomTypeRequest.Edit
            {
                RoomTypeId = edit.Id,
                Name = edit.Name,
                Description = edit.Description,
                MaxGuests = edit.MaxGuests,
                SizeInSquareMeters = edit.SizeInSquareMeters,
                View = edit.View,
                Policies = edit.Policies,
                PhotoUrls = edit.PhotoUrls.ToList(),
                AmenityIds = edit.AmenityIds.ToList(),
                BedConfigurations = beds,
                Translations = translations,
            };
        });

    private async Task OpenFormAsync(Func<Task<RoomTypeRequest.Form?>> createForm)
    {
        if (!await _guard.ConfirmDiscardAsync())
            return;

        _formError = null;
        var form = await createForm();
        _formModel = form;
        _formSnapshot = form is null ? null : Snapshot(form);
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

    private void ToggleAmenity(int amenityId, bool isTicked)
    {
        _formModel!.AmenityIds.Remove(amenityId);
        if (isTicked)
            _formModel.AmenityIds.Add(amenityId);
    }

    // an empty row the admin fills in, ignored by the server when left empty
    private void AddPhoto() => _formModel!.PhotoUrls.Add(string.Empty);

    private void RemovePhoto(int index) => _formModel!.PhotoUrls.RemoveAt(index);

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
                RoomTypeRequest.Edit edit => await RoomTypeService.EditAsync(edit),
                RoomTypeRequest.Create create => await RoomTypeService.CreateAsync(create),
                _ => throw new InvalidOperationException("The form has no model."),
            };

            // form stays open so the admin can fix the name, for example a duplicate
            // * the common interface has no IsSuccess, the status says the same
            if (result.Status != ResultStatus.Ok)
            {
                _formError = result.FirstError("The room type could not be saved.");
                return;
            }

            var name = _formModel!.Name.Trim();
            CloseForm();
            Toasts.Success($"Room type '{name}' saved.");
            await LoadAsync();
        }
        finally
        {
            _isSaving = false;
        }
    }

    // the open form closes first, the guard asks when it has unsaved changes
    private async Task<bool> AskDeleteAsync()
    {
        if (!await _guard.ConfirmDiscardAsync())
            return false;

        CloseForm();
        return true;
    }

    private async Task DeleteAsync(RoomTypeDto.Index roomType)
    {
        var result = await RoomTypeService.DeleteAsync(roomType.Id);

        if (!result.IsSuccess)
        {
            Toasts.Error(result.FirstError("The room type could not be deleted."));
            return;
        }

        Toasts.Success($"Room type '{roomType.Name}' deleted.");
        await LoadAsync();
    }

    private async Task SetActiveAsync(RoomTypeDto.Index roomType, bool isActive)
    {
        var result = isActive
            ? await RoomTypeService.ActivateAsync(roomType.Id)
            : await RoomTypeService.DeactivateAsync(roomType.Id);

        var success = isActive
            ? $"'{roomType.Name}' is open for sale again."
            : $"'{roomType.Name}' is closed for sale. Its rooms are hidden from guests, existing bookings are kept.";

        // * the ToggleSwitch goes back by itself when the change is refused
        if (Toasts.FromResult(result, success, "The room type could not be changed."))
            await LoadAsync();
    }

    private static string NameOf(AmenityDto.Admin amenity)
        => amenity.Names.GetValueOrDefault(Languages.Default) ?? "—";

    // every language in the dictionary, so each input has an entry to write to
    private static Dictionary<string, string?> EmptyTexts()
        => Languages.Supported.ToDictionary(language => language, string? (_) => string.Empty);

    // one empty entry per language other than english, so each input has an object to write to
    // a language tab gets a dot when it has any text, so the admin sees which languages are still missing
    private bool HasTranslation(string language)
        => !string.IsNullOrWhiteSpace(_formModel?.BedConfigurations.GetValueOrDefault(language))
           || _formModel?.Translations.GetValueOrDefault(language) is { } texts
              && new[] { texts.Name, texts.Description, texts.View, texts.Policies }.Any(text => !string.IsNullOrWhiteSpace(text));

    private static Dictionary<string, RoomTypeDto.Texts> EmptyTranslations()
        => Languages.Supported.Where(language => language != Languages.Default).ToDictionary(language => language, _ => new RoomTypeDto.Texts());

    // json of the form, compared to know if the admin changed something, the ids are sorted so ticking and unticking is no change
    private static string Snapshot(RoomTypeRequest.Form form)
        => JsonSerializer.Serialize(new
        {
            form.Name,
            form.Description,
            form.MaxGuests,
            form.SizeInSquareMeters,
            form.View,
            form.Policies,
            form.PhotoUrls,
            Ids = form.AmenityIds.Order(),
            form.BedConfigurations,
            form.Translations,
        });
}
