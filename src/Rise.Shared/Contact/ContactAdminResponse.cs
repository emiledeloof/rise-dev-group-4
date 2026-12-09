namespace Rise.Shared.Contact;

/// <summary>
/// Responses returned by the admin contact request endpoints.
/// </summary>
public static class ContactAdminResponse
{
    public class Index
    {
        public required IReadOnlyList<ContactRequestDto.Index> ContactRequests { get; init; }
    }
}
