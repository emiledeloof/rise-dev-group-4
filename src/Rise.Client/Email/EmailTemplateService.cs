using System.Net.Http.Json;
using Rise.Client.Common;
using Rise.Shared.Email;

namespace Rise.Client.Email;

public class EmailTemplateService(HttpClient httpClient) : IEmailTemplateService
{
    private const string Url = "/api/email-templates";

    public async Task<Result<IEnumerable<EmailTemplateSummaryDto>>> GetAllAsync(CancellationToken ct = default)
    {
        var response = await httpClient.GetAsync(Url, ct);
        return await ResultReader.ReadAsync<IEnumerable<EmailTemplateSummaryDto>>(response, ct);
    }

    public async Task<Result<EmailTemplateDto>> GetByKeyAsync(string key, CancellationToken ct = default)
    {
        var response = await httpClient.GetAsync($"{Url}/{Uri.EscapeDataString(key)}", ct);
        return await ResultReader.ReadAsync<EmailTemplateDto>(response, ct);
    }

    public async Task<Result> EditAsync(EmailTemplateRequest.Edit request, CancellationToken ct = default)
    {
        var response = await httpClient.PutAsJsonAsync(Url, request, ct);
        return await ResultReader.ReadAsync(response, ct);
    }
}
