using Destructurama.Attributed;
namespace Rise.Shared.PromotionCodes;

/// <summary>
/// Promotion code data shared between client and server.
/// </summary>
public static class PromotionCodeDto
{
    /// <summary>
    /// Promotion code item displayed in the admin backoffice list.
    /// </summary>
    public class Index
    {
        public required int Id { get; set; }
        public required string Code { get; set; }
        public required PromotionCodeDiscountType DiscountType { get; set; }
        public required decimal Value { get; set; }
        public required DateOnly ValidFrom { get; set; }
        public required DateOnly ValidTo { get; set; }
        [LogMasked]
        public string? EmailRestriction { get; set; }
        public required PromotionCodeAppliesTo AppliesTo { get; set; }
        public required bool IsActive { get; set; }
    }
}

