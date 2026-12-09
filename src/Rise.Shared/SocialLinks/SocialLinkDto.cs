namespace Rise.Shared.SocialLinks;

/// <summary>
/// social media link data sent from the server to the client
/// </summary>
public static class SocialLinkDto
{
    /// <summary>
    /// one link, the same for the footer of the site and the row of the admin list
    /// </summary>
    public class Index
    {
        /// <summary>id of the link in the database</summary>
        public required int Id { get; set; }

        /// <summary>name of the channel, eg Instagram</summary>
        public required string Name { get; set; }

        /// <summary>page of the estate on that channel, an http or https address</summary>
        public required string Url { get; set; }

        /// <summary>logo, an image of the media library, eg api/media/12</summary>
        public required string LogoUrl { get; set; }
    }
}
