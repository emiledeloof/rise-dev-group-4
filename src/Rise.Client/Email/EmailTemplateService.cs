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

    public async Task<Result<EmailTemplateDto>> GetByKeyAsync(string key, string language, CancellationToken ct = default)
    {
        var response = await httpClient.GetAsync(
            $"{Url}/{Uri.EscapeDataString(key)}?language={Uri.EscapeDataString(language)}", ct);
        return await ResultReader.ReadAsync<EmailTemplateDto>(response, ct);
    }

    public async Task<Result> EditAsync(EmailTemplateRequest.Edit request, CancellationToken ct = default)
    {
        var response = await httpClient.PutAsJsonAsync(Url, request, ct);
        return await ResultReader.ReadAsync(response, ct);
    }

    public async Task<Result<EmailTemplateTestDefaultsDto>> GetTestDefaultsAsync(CancellationToken ct = default)
    {
        var response = await httpClient.GetAsync($"{Url}/test-defaults", ct);
        return await ResultReader.ReadAsync<EmailTemplateTestDefaultsDto>(response, ct);
    }

    public async Task<Result> SendTestAsync(EmailTemplateRequest.SendTest request, CancellationToken ct = default)
    {
        var response = await httpClient.PostAsJsonAsync($"{Url}/{Uri.EscapeDataString(request.Key)}/test-email", request, ct);
        return await ResultReader.ReadAsync(response, ct);
    }

    public async Task<Result<IEnumerable<string>>> TranslateAsync(EmailTemplateRequest.Translate request, CancellationToken ct = default)
    {
        var response = await httpClient.PostAsJsonAsync($"{Url}/{request.Id}/translate", request, ct);
        return await ResultReader.ReadAsync<IEnumerable<string>>(response, ct);
    }
}
