namespace Rise.Domain.SocialLinks;

/// <summary>
/// A social media channel of the estate (e.g. Instagram), shown with its logo in the footer of the public site.
/// </summary>
public class SocialLink : Entity
{
    public const int NameMaxLength = 50;
    public const int UrlMaxLength = 500;

    private string _name = string.Empty;
    private string _url = string.Empty;
    private string _logoUrl = string.Empty;

    /// <summary>
    /// name of the channel, e.g. Instagram, unique among the links (checked by the service, case ignored)
    /// </summary>
    public string Name
    {
        get => _name;
        set
        {
            var name = Guard.Against.NullOrWhiteSpace(value).Trim();
            Guard.Against.StringTooLong(name, NameMaxLength);
            _name = name;
        }
    }

    /// <summary>
    /// absolute http or https address of the page of the estate on that channel
    /// </summary>
    public string Url
    {
        get => _url;
        set
        {
            var url = Guard.Against.NullOrWhiteSpace(value).Trim();
            Guard.Against.StringTooLong(url, UrlMaxLength);
            // ! a guest clicks this link, javascript: or file: must never get in
            if (!IsWebAddress(url))
                throw new ArgumentException("The link must be an http or https address.", nameof(value));
            _url = url;
        }
    }

    /// <summary>
    /// url of the logo image, an image of the media library, e.g. api/media/12
    /// </summary>
    public string LogoUrl
    {
        get => _logoUrl;
        set
        {
            var logo = Guard.Against.NullOrWhiteSpace(value).Trim();
            Guard.Against.StringTooLong(logo, UrlMaxLength);
            _logoUrl = logo;
        }
    }

    /// <summary>
    /// Entity Framework Core Constructor
    /// </summary>
    private SocialLink()
    {
    }

    public SocialLink(string name, string url, string logoUrl)
    {
        Name = name;
        Url = url;
        LogoUrl = logoUrl;
    }

    /// <summary>
    /// true for an absolute http or https address with a host, e.g. https://www.instagram.com/stazzu
    /// </summary>
    public static bool IsWebAddress(string? url)
        => Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
           && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
           && !string.IsNullOrEmpty(uri.Host);
}
