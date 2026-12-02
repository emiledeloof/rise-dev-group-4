using Rise.Client.Common;
using Rise.Shared.Contact;

namespace Rise.Client.Contact;

/// <summary>
/// Client implementation of <see cref="IContactAdminService"/> for admin contact request management.
/// </summary>
public class ContactAdminService(HttpClient httpClient) : IContactAdminService
{
    private const string Url = "/api/contact-requests";

    public async Task<Result<ContactAdminResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync(Url, ctx);
        return await ResultReader.ReadAsync<ContactAdminResponse.Index>(response, ctx);
    }

    public async Task<Result> MarkAsReadAsync(int contactRequestId, CancellationToken ctx = default)
    {
        var response = await httpClient.PutAsync($"{Url}/{contactRequestId}/read", null, ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }

    public async Task<Result> DeleteAsync(int contactRequestId, CancellationToken ctx = default)
    {
        var response = await httpClient.DeleteAsync($"{Url}/{contactRequestId}", ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }
}
