using Rise.Client.Common;
using Rise.Shared.Common;
using Rise.Shared.Invoice;

namespace Rise.Client.Invoice;

public class InvoiceService(HttpClient httpClient) : IInvoiceService
{
    public async Task<Result<InvoiceResponse.Index>> GetIndexAsync(QueryRequest.SkipTake request, CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync($"/api/invoices{request}", ctx);

        return await ResultReader.ReadAsync<InvoiceResponse.Index>(response, ctx);
    }
}
