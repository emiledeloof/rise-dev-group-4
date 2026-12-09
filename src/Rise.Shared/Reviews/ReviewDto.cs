using Destructurama.Attributed;

namespace Rise.Shared.Reviews;

/// <summary>
/// review data sent from the server to the client
/// </summary>
public static class ReviewDto
{
    /// <summary>
    /// where a review comes from, decides the attribution shown on the card
    /// </summary>
    public enum Origin
    {
        Direct,
        Google,
    }

    /// <summary>
    /// one review card
    /// </summary>
    public class Summary
    {
        public required int Id { get; set; }

        public required Origin Source { get; set; }

        // name of the guest, as shown at the source
        public required string AuthorName { get; set; }

        // profile of the author at the source, Google asks to link the name to it
        public string? AuthorUrl { get; set; }

        // 1 to 5 stars
        public required int Rating { get; set; }

        // the review in the language it was written in
        public required string Text { get; set; }

        // language of the text, eg en, null when unknown, used as lang attribute
        public string? LanguageCode { get; set; }

        // when the guest wrote the review, utc
        public required DateTime PublishedAt { get; set; }
    }

    /// <summary>
    /// one review in the admin list, with its visibility on the website
    /// </summary>
    public class Admin
    {
        public required int Id { get; set; }

        public required Origin Source { get; set; }

        // name of the guest, as shown at the source
        public required string AuthorName { get; set; }

        // 1 to 5 stars
        public required int Rating { get; set; }

        // the review in the language it was written in
        public required string Text { get; set; }

        // language of the text, eg en, null when unknown
        public string? LanguageCode { get; set; }

        // when the guest wrote the review, utc
        public required DateTime PublishedAt { get; set; }

        // shown on the homepage and the reviews page
        public required bool IsPublished { get; set; }

        // the stay a guest reviewed from their booking page, null for a Google review
        public string? BookingNumber { get; set; }
    }

    /// <summary>
    /// the review a guest wrote about their stay, shown back on their booking page
    /// </summary>
    public class Guest
    {
        // 1 to 5 stars
        public required int Rating { get; set; }

        [LogMasked]
        public required string Text { get; set; }

        // the name the guest chose to be shown with
        [LogMasked]
        public required string AuthorName { get; set; }

        // false while the admin did not publish it yet
        public required bool IsPublished { get; set; }
    }
}
