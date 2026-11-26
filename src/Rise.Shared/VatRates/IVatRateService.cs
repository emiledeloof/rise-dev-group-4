namespace Rise.Shared.VatRates;

/// <summary>
/// the VAT pcts the admin can pick for the global setting, the extra services and the free bill lines
/// the server implements it with the database, the client with http
/// </summary>
public interface IVatRateService
{
    /// <summary>
    /// all rates that are not deleted, highest pct first
    /// </summary>
    Task<Result<VatRateResponse.Index>> GetIndexAsync(CancellationToken ctx = default);

    /// <summary>
    /// adds a rate, conflict when the pct already exists
    /// </summary>
    Task<Result<VatRateResponse.Create>> CreateAsync(VatRateRequest.Create request, CancellationToken ctx = default);

    /// <summary>
    /// changes a rate, the global setting and the extra services with the old pct follow, the existing bills don't
    /// </summary>
    Task<Result> EditAsync(VatRateRequest.Edit request, CancellationToken ctx = default);

    /// <summary>
    /// removes a rate, conflict while the global setting or an extra service uses it
    /// </summary>
    Task<Result> DeleteAsync(int vatRateId, CancellationToken ctx = default);
}
