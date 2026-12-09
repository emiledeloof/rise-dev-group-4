namespace Rise.Shared.Content;

public static class ContentDto
{
    public const string TextType = "Text";
    public const string ImageType = "Image";

    public class PageSummary
    {
        public required string PageKey { get; set; }
        public required string Title { get; set; }
        public required string PublicRoute { get; set; }
        public bool IsLocalized { get; set; } = true;
    }

    public class Entry
    {
        public required string FieldKey { get; set; }
        public required string Type { get; set; }
        public required string Label { get; set; }
        public required string Value { get; set; }
        public required string DefaultValue { get; set; }
        /// <summary>
        /// True when the displayed value falls back to the default language or catalog default.
        /// </summary>
        public bool IsFallback { get; set; }

        /// <summary>
        /// In the default language only: the other languages without their own value, they show this one.
        /// </summary>
        public List<string> FollowedBy { get; set; } = [];
    }

    public class PageContent
    {
        public required string PageKey { get; set; }
        public required string Title { get; set; }
        public required string PublicRoute { get; set; }
        public required string Language { get; set; }
        public bool IsLocalized { get; set; } = true;
        public required List<Entry> Entries { get; set; } = [];

        public string Get(string fieldKey, string fallback = "")
            => Entries.FirstOrDefault(x => x.FieldKey.Equals(fieldKey, StringComparison.OrdinalIgnoreCase))?.Value ?? fallback;
    }
}
