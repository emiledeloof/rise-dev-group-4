namespace Rise.Shared.ExtraServices;

/// <summary>
/// Service contract for the extra services of the catalogue.
/// Implemented by ExtraServiceService on the server and on the client.
/// </summary>
public interface IExtraServiceService
{
    /// <summary>
    /// Gets all extra services, optionally filtered by active status only.
    /// </summary>
    Task<Result<ExtraServiceResponse.Index>> GetIndexAsync(bool onlyActive = false, CancellationToken ctx = default);
}
