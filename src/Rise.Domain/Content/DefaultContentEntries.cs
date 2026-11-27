namespace Rise.Domain.Content;

/// <summary>
/// Catalog of editable page slots and their default English/media values.
/// Keeps the page structure fixed while allowing admins to customize texts and images per language.
/// </summary>
public static class DefaultContentEntries
{
    public sealed record PageDefinition(string PageKey, string Title, string PublicRoute);

    public sealed record FieldDefinition(
        string PageKey,
        string FieldKey,
        ContentType Type,
        string Label,
        string DefaultValue);

    public static readonly IReadOnlyList<PageDefinition> Pages =
    [
        new("home", "Home", "/"),
        new("estate", "Estate", "/estate"),
        new("rooms", "Rooms", "/rooms"),
        new("contact", "Contact", "/contact"),
        new("reviews", "Reviews", "/reviews"),
        new("legal", "Legal", "/privacy"),
        new("layout", "Header & Footer", "/"),
    ];

    public static readonly IReadOnlyList<FieldDefinition> Fields =
    [
        // Home
        new("home", "hero.title", ContentType.Text, "Hero title", "A tranquil retreat in Sardinia"),
        new("home", "hero.image.1", ContentType.Image, "Hero slide 1", "/images/hero-1-house.jpg"),
        new("home", "hero.image.2", ContentType.Image, "Hero slide 2", "/images/hero-2-room.jpg"),
        new("home", "hero.image.3", ContentType.Image, "Hero slide 3", "/images/hero-3-sunset.jpg"),
        new("home", "hero.image.4", ContentType.Image, "Hero slide 4", "/images/hero-4-beach.jpg"),
        new("home", "hero.image.5", ContentType.Image, "Hero slide 5", "/images/hero-5-coast.jpg"),
        new("home", "estate.eyebrow", ContentType.Text, "Estate section eyebrow", "The estate"),
        new("home", "estate.title", ContentType.Text, "Estate section title", "An old manor farm surrounded by vineyards"),
        new("home", "estate.body", ContentType.Text, "Estate section description", "Stazzu La Vigna di Maria stands on 2.4 hectares of gardens, two small vineyards and a wood with granite rocks and caves."),
        new("home", "estate.image", ContentType.Image, "Estate section image", "/images/estate.jpg"),

        // Estate
        new("estate", "hero.title", ContentType.Text, "Estate page title", "The Estate"),
        new("estate", "hero.subtitle", ContentType.Text, "Estate page subtitle", "2.4 hectares of Sardinian countryside, vineyards, and quiet granite hills."),
        new("estate", "story.body", ContentType.Text, "Estate story", "Discover the history of Stazzu La Vigna di Maria, nestled between the coast and the hills of northern Sardinia."),
        new("estate", "gallery.image.1", ContentType.Image, "Estate photo 1", "/images/estate.jpg"),
        new("estate", "gallery.image.2", ContentType.Image, "Estate photo 2", "/images/estate-2.jpg"),
        new("estate", "gallery.image.3", ContentType.Image, "Estate photo 3", "/images/estate-3.jpg"),
        new("estate", "gallery.image.4", ContentType.Image, "Estate photo 4", "/images/estate-4.jpg"),
        new("estate", "gallery.image.5", ContentType.Image, "Estate photo 5", "/images/estate-5.jpg"),

        // Rooms
        new("rooms", "header.title", ContentType.Text, "Rooms page title", "Our Rooms"),
        new("rooms", "header.subtitle", ContentType.Text, "Rooms page subtitle", "Comfortable rooms designed for a peaceful stay on the estate."),

        // Contact
        new("contact", "header.title", ContentType.Text, "Contact page title", "Contact Us"),
        new("contact", "header.intro", ContentType.Text, "Contact intro text", "Have a question about your stay or the estate? Reach out to us directly."),
        new("contact", "details.address", ContentType.Text, "Address", "Località La Vigna di Maria, Sardinia, Italy"),
        new("contact", "details.phone", ContentType.Text, "Phone number", "+39 000 000 0000"),
        new("contact", "details.email", ContentType.Text, "Email address", "info@lavignadimaria.it"),

        // Reviews
        new("reviews", "header.title", ContentType.Text, "Reviews page title", "Guest Reviews"),
        new("reviews", "header.subtitle", ContentType.Text, "Reviews page subtitle", "What our guests say about their stay at Stazzu La Vigna di Maria."),

        // Legal
        new("legal", "privacy.title", ContentType.Text, "Privacy policy title", "Privacy Policy"),
        new("legal", "privacy.body", ContentType.Text, "Privacy policy content", "We respect your privacy and process personal booking data solely to manage your reservation."),
        new("legal", "terms.title", ContentType.Text, "Terms & conditions title", "Terms & Conditions"),
        new("legal", "terms.body", ContentType.Text, "Terms & conditions content", "Standard booking, check-in, and cancellation terms apply to all reservations."),

        // Header & Footer
        new("layout", "brand.logo", ContentType.Image, "Brand logo", "/images/logo-white.png"),
        new("layout", "footer.tagline", ContentType.Text, "Footer tagline", "A peaceful Sardinian manor farm surrounded by vineyards and nature."),
        new("layout", "footer.instagram", ContentType.Text, "Instagram URL", "https://instagram.com"),
        new("layout", "footer.facebook", ContentType.Text, "Facebook URL", "https://facebook.com"),
        new("layout", "footer.copyright", ContentType.Text, "Copyright text", "© Stazzu La Vigna di Maria. All rights reserved."),
    ];

    public static PageDefinition? FindPage(string? pageKey)
    {
        if (string.IsNullOrWhiteSpace(pageKey))
            return null;
        var key = pageKey.Trim().ToLowerInvariant();
        return Pages.FirstOrDefault(p => p.PageKey == key);
    }

    public static IReadOnlyList<FieldDefinition> FieldsForPage(string pageKey)
    {
        var key = pageKey.Trim().ToLowerInvariant();
        return Fields.Where(f => f.PageKey == key).ToList();
    }

    public static FieldDefinition? FindField(string pageKey, string fieldKey)
    {
        var pKey = pageKey.Trim().ToLowerInvariant();
        var fKey = fieldKey.Trim().ToLowerInvariant();
        return Fields.FirstOrDefault(f => f.PageKey == pKey && f.FieldKey == fKey);
    }
}
