namespace Rise.Shared.Contact;

/// <summary>
/// Admin contract for viewing and deleting guest contact requests.
/// </summary>
public interface IContactAdminService
{
    Task<Result<ContactAdminResponse.Index>> GetIndexAsync(CancellationToken ctx = default);
    Task<Result> DeleteAsync(int contactRequestId, CancellationToken ctx = default);
}
