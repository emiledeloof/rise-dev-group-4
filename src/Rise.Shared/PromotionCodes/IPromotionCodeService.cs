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

    Task<Result> ActivateAsync(int id, CancellationToken ctx = default);

    Task<Result> DeactivateAsync(int id, CancellationToken ctx = default);

    Task<Result<PromotionCodeResponse.Validate>> ValidateAsync(
        PromotionCodeRequest.Validate request,
        CancellationToken ctx = default);
}
