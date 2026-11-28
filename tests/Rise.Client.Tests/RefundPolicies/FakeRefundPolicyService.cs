using Ardalis.Result;
using Rise.Shared.RefundPolicies;

namespace Rise.Client.RefundPolicies;

/// <summary>
/// in memory IRefundPolicyService for the page tests, Flexible used by a rate, Strict unused
/// </summary>
public class FakeRefundPolicyService : IRefundPolicyService
{
    public Result<RefundPolicyResponse.Index> IndexAnswer { get; set; } = Result.Success(new RefundPolicyResponse.Index
    {
        Policies =
        [
            new RefundPolicyDto.Index { Id = 1, Name = "Flexible", FullRefundDays = 30, PartialRefundDays = 7, PartialRefundPercent = 50, RateCount = 1 },
            new RefundPolicyDto.Index { Id = 2, Name = "Strict", FullRefundDays = 14, PartialRefundDays = 3, PartialRefundPercent = 25, RateCount = 0 },
        ],
    });

    public Result<RefundPolicyResponse.Create> CreateAnswer { get; set; } =
        Result.Success(new RefundPolicyResponse.Create { Id = 3, Name = "Semi-flexible" });

    public Result EditAnswer { get; set; } = Result.Success();

    public Result DeleteAnswer { get; set; } = Result.Success();

    public int IndexCalls { get; private set; }
    public List<RefundPolicyRequest.Create> CreateRequests { get; } = [];
    public List<RefundPolicyRequest.Edit> EditRequests { get; } = [];
    public List<int> DeleteRequests { get; } = [];

    public Task<Result<RefundPolicyResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        IndexCalls++;
        return Task.FromResult(IndexAnswer);
    }

    public Task<Result<RefundPolicyResponse.Create>> CreateAsync(RefundPolicyRequest.Create request, CancellationToken ctx = default)
    {
        CreateRequests.Add(request);
        return Task.FromResult(CreateAnswer);
    }

    public Task<Result> EditAsync(RefundPolicyRequest.Edit request, CancellationToken ctx = default)
    {
        EditRequests.Add(request);
        return Task.FromResult(EditAnswer);
    }

    public Task<Result> DeleteAsync(int id, CancellationToken ctx = default)
    {
        DeleteRequests.Add(id);
        return Task.FromResult(DeleteAnswer);
    }
}
