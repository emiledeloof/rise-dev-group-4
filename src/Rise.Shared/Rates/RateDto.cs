using Rise.Shared.Common;

namespace Rise.Shared.Rooms;

/// <summary>
/// rate data sent from the server to the client, same idea as RoomDto
/// </summary>
public static class RateDto
{
    /// <summary>
    /// An extra service included in a rate package.
    /// </summary>
    public class IncludedService
    {
        public required int Id { get; set; }
        public required string Name { get; set; }
        public decimal Price { get; set; }
    }

    /// <summary>
    /// one rate of a free room, eg non-refundable, with its price for the searched stay
    /// </summary>
    public class Available
    {
        // id of the rate in the db, needed later to book this exact rate
        public required int Id { get; set; }

        // name shown to the guest, eg Non-refundable
        public required string Name { get; set; }

        // conditions of the rate, eg no refund after booking, a rate can have none
        public string? Description { get; set; }

        // price for 1 night with this rate
        public required decimal PricePerNight { get; set; }

        // price for the whole stay with this rate, from PriceCalculator
        public required decimal TotalPrice { get; set; }

        // price for the whole stay without VAT, for information only, TotalPrice already includes the VAT
        // null when VAT is disabled or 0, so the client never shows a misleading comparison
        public decimal? TotalPriceExclVat { get; set; }

        // true for a refundable rate, shared cant see the domain enum
        public required bool IsRefundable { get; set; }

        // 100 pct refund up to this nb of days before arrival
        public required int FullRefundDays { get; set; }

        // partial refund up to this nb of days before arrival
        public required int PartialRefundDays { get; set; }

        // pct refunded in the partial period, eg 50
        public required int PartialRefundPercent { get; set; }

        // min nb of nights a guest must book, a rate that needs more than the stay is shown but cant be picked
        public int MinNights { get; set; } = 1;

        // Null start/end dates mean the rate has no lower/upper availability bound.
        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }

        /// <summary>
        /// Extra services included in this rate package.
        /// </summary>
        public IEnumerable<IncludedService> IncludedServices { get; set; } = [];
    }

    /// <summary>
    /// name and conditions of a rate in one language, an empty one shows the english text to the guest
    /// </summary>
    public class Texts
    {
        public string? Name { get; set; }
        public string? Description { get; set; }

        /// <summary>
        /// true when every translation fits the rate columns, name 100 and conditions 500 characters
        /// </summary>
        public static bool AllFit(IReadOnlyDictionary<string, Texts>? translations)
            => translations is null || translations.All(t =>
                Languages.IsSupported(t.Key) && t.Key != Languages.Default
                && (t.Value.Name?.Trim().Length ?? 0) <= 100
                && (t.Value.Description?.Trim().Length ?? 0) <= 500);
    }

    /// <summary>
    /// one row of the admin rates page, with what the edit form needs
    /// </summary>
    public class Index
    {
        public required int Id { get; set; }
        public required string Name { get; set; }
        public required string RoomName { get; set; }
        public required decimal PricePerNight { get; set; }
        public required bool IsActive { get; set; }
        public string? Description { get; set; }

        // min nb of nights a guest must book
        public required int MinNights { get; set; }

        // true for a refundable rate, shared cant see the domain enum
        public required bool IsRefundable { get; set; }

        // policy of a refundable rate, null for a non refundable one
        public int? RefundPolicyId { get; set; }
        public string? RefundPolicyName { get; set; }

        // rules of the policy, 0 for a non refundable rate
        // 100 pct refund up to this nb of days before arrival
        public required int FullRefundDays { get; set; }

        // partial refund up to this nb of days before arrival
        public required int PartialRefundDays { get; set; }

        // pct refunded in the partial period, eg 50
        public required int PartialRefundPercent { get; set; }
        // Null start/end dates mean the rate has no lower/upper availability bound.
        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }

        /// <summary>
        /// Extra services included in this rate package.
        /// </summary>
        public IEnumerable<IncludedService> IncludedServices { get; set; } = [];

        /// <summary>
        /// name and conditions per language code other than english, only the languages that have a text
        /// </summary>
        public IReadOnlyDictionary<string, Texts> Translations { get; set; } = new Dictionary<string, Texts>();
    }
}
