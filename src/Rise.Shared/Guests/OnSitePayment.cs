namespace Rise.Shared.Guests;

public static partial class GuestRequest
{
    /// <summary>
    /// the admin allows or forbids a guest to pay on site, the guest id comes from the route
    /// </summary>
    public sealed class SetOnSitePayment
    {
        public int GuestId { get; set; }

        public bool CanPayOnSite { get; set; }
    }

    /// <summary>
    /// checkout asks if the email typed by the guest may pay on site, the email goes in the body, never in the url
    /// </summary>
    public sealed class OnSitePaymentEligibility
    {
        public string Email { get; set; } = string.Empty;

        public class Validator : AbstractValidator<OnSitePaymentEligibility>
        {
            public Validator()
            {
                RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(250);
            }
        }
    }
}

public static partial class GuestResponse
{
    /// <summary>
    /// only a yes or no, nothing else about the guest (GDPR)
    /// </summary>
    public sealed class OnSitePaymentEligibility
    {
        public bool IsEligible { get; init; }
    }
}
