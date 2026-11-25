using Ardalis.Result;
using Rise.Shared.VatRates;

namespace Rise.Client.VatRates;

/// <summary>
/// in memory IVatRateService for the page tests, the Italian rates by default, every answer can be replaced by a test
/// </summary>
public class FakeVatRateService : IVatRateService
{
    public static IReadOnlyList<VatRateDto.Index> ItalianRates { get; } =
    [
        new() { Id = 1, Name = "Aliquota ordinaria", Percentage = 22m },
        new() { Id = 2, Name = "Aliquota ridotta", Percentage = 10m },
        new() { Id = 3, Name = "Aliquota ridotta", Percentage = 5m },
        new() { Id = 4, Name = "Aliquota minima", Percentage = 4m },
        new() { Id = 5, Name = "Esente", Percentage = 0m },
    ];

    public Result<VatRateResponse.Index> IndexAnswer { get; set; } = Result.Success(new VatRateResponse.Index { VatRates = ItalianRates });

    public Result<VatRateResponse.Create> CreateAnswer { get; set; } = Result.Success(new VatRateResponse.Create { Id = 6 });

    public Result EditAnswer { get; set; } = Result.Success();

    public Result DeleteAnswer { get; set; } = Result.Success();

    public VatRateRequest.Create? LastCreate { get; private set; }
    public VatRateRequest.Edit? LastEdit { get; private set; }
    public List<int> Deleted { get; } = [];

    public Task<Result<VatRateResponse.Index>> GetIndexAsync(CancellationToken ctx = default) => Task.FromResult(IndexAnswer);

    public Task<Result<VatRateResponse.Create>> CreateAsync(VatRateRequest.Create request, CancellationToken ctx = default)
    {
        LastCreate = request;
        return Task.FromResult(CreateAnswer);
    }

    public Task<Result> EditAsync(VatRateRequest.Edit request, CancellationToken ctx = default)
    {
        LastEdit = request;
        return Task.FromResult(EditAnswer);
    }

    public Task<Result> DeleteAsync(int vatRateId, CancellationToken ctx = default)
    {
        Deleted.Add(vatRateId);
        return Task.FromResult(DeleteAnswer);
    }
}
