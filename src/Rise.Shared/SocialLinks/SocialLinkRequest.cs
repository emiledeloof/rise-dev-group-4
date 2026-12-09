using System.Text.RegularExpressions;
using Rise.Shared.Media;

namespace Rise.Shared.SocialLinks;

/// <summary>
/// requests sent by the social media part of the content manager
/// </summary>
public static partial class SocialLinkRequest
{
    /// <summary>most links the footer shows, more would no longer fit on one line of a phone</summary>
    public const int MaxLinks = 10;

    /// <summary>same limit as the name column</summary>
    public const int NameMaxLength = 50;

    /// <summary>same limit as the url and logo columns</summary>
    public const int UrlMaxLength = 500;

    public const string TooManyLinksMessage = "The footer shows at most 10 social media links, delete one first.";

    public const string LogoNotInLibraryMessage = "This logo is no longer in the media library, please choose another one.";

    /// <summary>msg for a name an other link already uses, case ignored</summary>
    public static string NameTakenMessage(string name) => $"A link named '{name.Trim()}' already exists.";

    /// <summary>
    /// true for an absolute http or https address with a host, the same rule as the entity of the server
    /// </summary>
    public static bool IsWebAddress(string? url)
        => Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
           && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
           && !string.IsNullOrEmpty(uri.Host);

    /// <summary>
    /// true for an image of the media library, eg api/media/12
    /// </summary>
    public static bool IsMediaImage(string? url) => url is not null && MediaImage().IsMatch(url.Trim());

    /// <summary>
    /// id of the media file of a logo, null when it is not an image of the library
    /// </summary>
    public static int? MediaId(string? url)
        => IsMediaImage(url) && int.TryParse(url!.Trim()[MediaUrls.Prefix.Length..], out var id) ? id : null;

    [GeneratedRegex(@"^api/media/[1-9][0-9]{0,9}$")]
    private static partial Regex MediaImage();

    /// <summary>
    /// fields of the create and edit forms, written once for both
    /// </summary>
    public abstract class Form
    {
        /// <summary>name of the channel, eg Instagram</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>page of the estate on that channel, eg https://www.instagram.com/stazzu</summary>
        public string Url { get; set; } = string.Empty;

        /// <summary>logo, an image of the media library, eg api/media/12</summary>
        public string LogoUrl { get; set; } = string.Empty;
    }

    /// <summary>
    /// rules shared by the create and edit forms
    /// </summary>
    // * abstract so fastendpoints only picks the validators of the real requests
    public abstract class FormValidator<TForm> : AbstractValidator<TForm> where TForm : Form
    {
        protected FormValidator()
        {
            RuleFor(x => x.Name)
                .Must(name => !string.IsNullOrWhiteSpace(name))
                .WithMessage("A name is required, for example Instagram.")
                .Must(name => name is null || name.Trim().Length <= NameMaxLength)
                .WithMessage($"The name cannot exceed {NameMaxLength} characters.");

            RuleFor(x => x.Url)
                .Must(url => !string.IsNullOrWhiteSpace(url))
                .WithMessage("A link is required.")
                .Must(url => url is null || url.Trim().Length <= UrlMaxLength)
                .WithMessage($"The link cannot exceed {UrlMaxLength} characters.")
                .Must(url => string.IsNullOrWhiteSpace(url) || IsWebAddress(url))
                .WithMessage("The link must be a full web address starting with https://, for example https://www.instagram.com/stazzu.");

            RuleFor(x => x.LogoUrl)
                .Must(logo => !string.IsNullOrWhiteSpace(logo))
                .WithMessage("A logo is required, upload one or choose it from the library.")
                .Must(logo => string.IsNullOrWhiteSpace(logo) || IsMediaImage(logo))
                .WithMessage("The logo must be an image of the media library.");
        }
    }

    /// <summary>
    /// new link, sent when the admin saves the create form
    /// </summary>
    public class Create : Form
    {
        /// <summary>checked on the client for feedback, then again on the server</summary>
        public class Validator : FormValidator<Create>
        {
        }
    }

    /// <summary>
    /// new name, link and logo of an existing link
    /// </summary>
    public class Edit : Form
    {
        /// <summary>id of the link to change</summary>
        public int SocialLinkId { get; set; }

        /// <summary>form rules plus a real id</summary>
        public class Validator : FormValidator<Edit>
        {
            public Validator()
            {
                RuleFor(x => x.SocialLinkId).GreaterThan(0);
            }
        }
    }
}

/// <summary>
/// answers of the social link endpoints
/// </summary>
public static class SocialLinkResponse
{
    /// <summary>
    /// every link, in the order they were added, no paging, there are at most <see cref="SocialLinkRequest.MaxLinks"/>
    /// </summary>
    public class Index
    {
        public required IReadOnlyList<SocialLinkDto.Index> Links { get; init; }
    }

    /// <summary>
    /// the link that was just created
    /// </summary>
    public class Create
    {
        /// <summary>id given by the database</summary>
        public required int Id { get; set; }
    }
}
