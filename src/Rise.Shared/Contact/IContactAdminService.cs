namespace Rise.Shared.Contact;

/// <summary>
/// Admin contract for viewing, marking as read, and permanently deleting guest contact requests.
/// </summary>
public interface IContactAdminService
{
    Task<Result<ContactAdminResponse.Index>> GetIndexAsync(CancellationToken ctx = default);
    Task<Result> MarkAsReadAsync(int contactRequestId, CancellationToken ctx = default);
    Task<Result> DeleteAsync(int contactRequestId, CancellationToken ctx = default);
}
