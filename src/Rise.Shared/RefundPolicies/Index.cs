namespace Rise.Shared.RefundPolicies;

public static partial class RefundPolicyResponse
{
    /// <summary>
    /// every policy, sorted by name, for the policies page and the rate forms
    /// </summary>
    public class Index
    {
        public required IEnumerable<RefundPolicyDto.Index> Policies { get; init; }
    }
}
