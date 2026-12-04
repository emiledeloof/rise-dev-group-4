using Microsoft.Extensions.Configuration;

namespace Rise.Services.Email;

/// <summary>
/// Link to the booking page of the guest, /booking/details/{AccessToken}, for the e-mails.
/// The site is the one Stripe sends the guest back to after paying, so there is no second url to configure.
/// ! not the host of the request: Stripe calls the webhook and the review e-mail job has no request, and a host header can be faked
/// </summary>
public static class GuestBookingLink
{
    /// <param name="accessToken">access token of the booking, or a sample one for a test e-mail</param>
    /// <returns>null when Stripe:SuccessUrl is not an http(s) url</returns>
    public static string? Create(IConfiguration configuration, string accessToken)
    {
        if (Uri.TryCreate(configuration["Stripe:SuccessUrl"], UriKind.Absolute, out var successUrl)
            && (successUrl.Scheme == Uri.UriSchemeHttp || successUrl.Scheme == Uri.UriSchemeHttps))
        {
            return $"{successUrl.GetLeftPart(UriPartial.Authority)}/booking/details/{Uri.EscapeDataString(accessToken)}";
        }

        return null;
    }
}
