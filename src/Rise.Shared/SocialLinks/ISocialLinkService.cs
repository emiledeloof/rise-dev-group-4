namespace Rise.Shared.SocialLinks;

/// <summary>
/// contract for the social media links, the server implements it with the database, the client with http
/// </summary>
public interface ISocialLinkService
{
    /// <summary>
    /// every link that is not deleted, in the order they were added, for the footer and the admin list
    /// </summary>
    Task<Result<SocialLinkResponse.Index>> GetIndexAsync(CancellationToken ctx = default);

    /// <summary>
    /// adds a link, invalid when the name is taken, the logo is not in the library or the footer is full
    /// </summary>
    Task<Result<SocialLinkResponse.Create>> CreateAsync(SocialLinkRequest.Create request, CancellationToken ctx = default);

    /// <summary>
    /// changes the name, link and logo, not found for an unknown link
    /// </summary>
    Task<Result> EditAsync(SocialLinkRequest.Edit request, CancellationToken ctx = default);

    /// <summary>
    /// removes the link from the footer, not found for an unknown link
    /// </summary>
    Task<Result> DeleteAsync(int socialLinkId, CancellationToken ctx = default);
}
