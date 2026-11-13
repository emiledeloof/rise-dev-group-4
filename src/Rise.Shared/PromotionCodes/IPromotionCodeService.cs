namespace Rise.Shared.PromotionCodes;

public interface IPromotionCodeService
{
    Task<Result<PromotionCodeResponse.Index>> GetIndexAsync(CancellationToken ctx = default);

    Task<Result<PromotionCodeResponse.Create>> CreateAsync(
        PromotionCodeRequest.Create request,
        CancellationToken ctx = default);

    Task<Result> EditAsync(
        PromotionCodeRequest.Edit request,
        CancellationToken ctx = default);
}
