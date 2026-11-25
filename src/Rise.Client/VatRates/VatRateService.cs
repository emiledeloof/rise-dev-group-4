using System.Net.Http.Json;
using Rise.Client.Common;
using Rise.Shared.VatRates;

namespace Rise.Client.VatRates;

/// <summary>client side of IVatRateService, calls the VAT rate endpoints over http</summary>
public class VatRateService(HttpClient httpClient) : IVatRateService
{
    private const string Url = "/api/vat-rates";

    /// <summary>get on the VAT rates url</summary>
    public async Task<Result<VatRateResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync(Url, ctx);
        return await ResultReader.ReadAsync<VatRateResponse.Index>(response, ctx);
    }

    /// <summary>post with the new rate in the body</summary>
    public async Task<Result<VatRateResponse.Create>> CreateAsync(VatRateRequest.Create request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync(Url, request, ctx);
        return await ResultReader.ReadAsync<VatRateResponse.Create>(response, ctx);
    }

    /// <summary>put with the changed rate in the body</summary>
    public async Task<Result> EditAsync(VatRateRequest.Edit request, CancellationToken ctx = default)
    {
        var response = await httpClient.PutAsJsonAsync(Url, request, ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }

    /// <summary>delete on the url of the rate</summary>
    public async Task<Result> DeleteAsync(int vatRateId, CancellationToken ctx = default)
    {
        var response = await httpClient.DeleteAsync($"{Url}/{vatRateId}", ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }
}
