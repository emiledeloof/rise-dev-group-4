namespace Rise.Shared.PromotionCodes;

public static partial class PromotionCodeResponse
{
    /// <summary>
    /// Response containing the list of promotion codes for the admin backoffice.
    /// </summary>
    public class Index
    {
        public required IEnumerable<PromotionCodeDto.Index> PromotionCodes { get; set; }
    }
}

