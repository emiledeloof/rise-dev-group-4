namespace Rise.Shared.RefundPolicies;

/// <summary>
/// refund policy data sent from the server to the client
/// </summary>
public static class RefundPolicyDto
{
    /// <summary>
    /// one row of the policies page, also one option in the rate forms
    /// </summary>
    public class Index
    {
        public required int Id { get; set; }
        public required string Name { get; set; }
        public required int FullRefundDays { get; set; }
        public required int PartialRefundDays { get; set; }
        public required int PartialRefundPercent { get; set; }

        // nb of rates using the policy, a policy in use can't be deleted
        public required int RateCount { get; set; }
    }
}
