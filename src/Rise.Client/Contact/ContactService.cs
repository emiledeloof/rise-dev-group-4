using System.Net.Http.Json;
using Rise.Client.Common;
using Rise.Shared.Contact;

namespace Rise.Client.Contact;

/// <summary>
/// Client implementation of <see cref="IContactService"/> calling the public contact API.
/// </summary>
public class ContactService(HttpClient httpClient) : IContactService
{
    public async Task<Result<ContactFormResponse.Create>> SubmitAsync(
        ContactFormRequest.Create request,
        CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync("/api/contact-requests", request, ctx);
        return await ResultReader.ReadAsync<ContactFormResponse.Create>(response, ctx);
    }
}
