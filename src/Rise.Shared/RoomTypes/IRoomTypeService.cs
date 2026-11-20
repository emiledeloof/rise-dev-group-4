namespace Rise.Shared.RoomTypes;

/// <summary>
/// contract for the admin room types page, the server implements it with the database, the client with http
/// </summary>
public interface IRoomTypeService
{
    /// <summary>
    /// all room types that are not deleted
    /// </summary>
    Task<Result<RoomTypeResponse.Index>> GetIndexAsync(CancellationToken ctx = default);

    /// <summary>
    /// one room type with its amenities and bed configurations for the edit form, NotFound when unknown or deleted
    /// </summary>
    Task<Result<RoomTypeDto.Edit>> GetForEditAsync(int roomTypeId, CancellationToken ctx = default);

    /// <summary>
    /// adds a room type, conflict when the name is already used
    /// </summary>
    Task<Result<RoomTypeResponse.Create>> CreateAsync(RoomTypeRequest.Create request, CancellationToken ctx = default);

    /// <summary>
    /// changes the name, description, capacity, characteristics, photos, amenities and bed configurations of a room type
    /// </summary>
    Task<Result> EditAsync(RoomTypeRequest.Edit request, CancellationToken ctx = default);

    /// <summary>
    /// opens a room type for sale, its rooms come back in the search of the guests
    /// </summary>
    Task<Result> ActivateAsync(int roomTypeId, CancellationToken ctx = default);

    /// <summary>
    /// closes a room type for sale, its rooms are hidden from the guests, the existing bookings are kept
    /// </summary>
    Task<Result> DeactivateAsync(int roomTypeId, CancellationToken ctx = default);

    /// <summary>
    /// deletes a room type, conflict when a room still uses it
    /// </summary>
    Task<Result> DeleteAsync(int roomTypeId, CancellationToken ctx = default);
}
