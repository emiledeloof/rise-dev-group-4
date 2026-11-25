namespace Rise.Shared.RefundPolicies;

/// <summary>
/// contract of the admin policies page, the server implements it with the db, the client with HttpClient
/// </summary>
public interface IRefundPolicyService
{
    /// <summary>
    /// every policy that is not deleted, with the nb of rates using it
    /// </summary>
    Task<Result<RefundPolicyResponse.Index>> GetIndexAsync(CancellationToken ctx = default);

    /// <summary>
    /// creates a policy, Conflict when the name is already used
    /// </summary>
    Task<Result<RefundPolicyResponse.Create>> CreateAsync(RefundPolicyRequest.Create request, CancellationToken ctx = default);

    /// <summary>
    /// changes a policy, NotFound when it doesn't exist, Conflict when the name is already used
    /// </summary>
    Task<Result> EditAsync(RefundPolicyRequest.Edit request, CancellationToken ctx = default);

    /// <summary>
    /// deletes a policy, Conflict when a rate still uses it
    /// </summary>
    Task<Result> DeleteAsync(int id, CancellationToken ctx = default);
}
