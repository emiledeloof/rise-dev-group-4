namespace Rise.Shared.ExtraServices;

/// <summary>
/// Service contract for the extra services a guest can add to a booking, eg breakfast.
/// Implemented by ExtraServiceService on the server and on the client.
/// </summary>
public interface IExtraServiceService
{
    /// <summary>
    /// Gets the active extra services a guest can add to a booking, prices include VAT when it is enabled.
    /// </summary>
    Task<Result<ExtraServiceResponse.Index>> GetAvailableAsync(CancellationToken ctx = default);
}
