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
        // Home (/)
        new("home", "hero.logo", ContentType.Image, "Hero logo", "images/home/logo-white.png"),
        new("home", "hero.title", ContentType.Text, "Hero title", "Slow days among vines and granite"),
        new("home", "hero.image.1", ContentType.Image, "Hero slide 1", "images/home/hero-1-house.jpg"),
        new("home", "hero.image.2", ContentType.Image, "Hero slide 2", "images/home/hero-2-room.jpg"),
        new("home", "hero.image.3", ContentType.Image, "Hero slide 3", "images/home/hero-3-sunset.jpg"),
        new("home", "hero.image.4", ContentType.Image, "Hero slide 4", "images/home/hero-4-beach.jpg"),
        new("home", "hero.image.5", ContentType.Image, "Hero slide 5", "images/home/hero-5-coast.jpg"),
        new("home", "estate.eyebrow", ContentType.Text, "Estate section eyebrow", "The estate"),
        new("home", "estate.title", ContentType.Text, "Estate section title", "A manor farm among two small vineyards"),
        new("home", "estate.body", ContentType.Text, "Estate section description", "Stazzu La Vigna di Maria stands on 2.4 hectares of gardens, two small vineyards and a wood with granite rocks and caves. In one of those caves we found a small statue of Mary, which gave the estate its name."),
        new("home", "estate.cta", ContentType.Text, "Estate button text", "Discover the estate"),
        new("home", "estate.image.1", ContentType.Image, "Estate photo 1", "images/home/estate.jpg"),
        new("home", "estate.image.2", ContentType.Image, "Estate photo 2", "images/home/estate-2.jpg"),
        new("home", "estate.image.3", ContentType.Image, "Estate photo 3", "images/home/estate-3.jpg"),
        new("home", "estate.image.4", ContentType.Image, "Estate photo 4", "images/home/estate-4.jpg"),
        new("home", "estate.image.5", ContentType.Image, "Estate photo 5", "images/home/estate-5.jpg"),
        new("home", "rooms.eyebrow", ContentType.Text, "Rooms section eyebrow", "Our rooms"),
        new("home", "rooms.title", ContentType.Text, "Rooms section title", "Three rooms, each with its own character"),
        new("home", "reviews.eyebrow", ContentType.Text, "Reviews section eyebrow", "Reviews"),
        new("home", "reviews.title", ContentType.Text, "Reviews section title", "What our guests say"),

        // Estate (/estate)
        new("estate", "hero.image", ContentType.Image, "Estate hero photo", "images/home/hero-1-house.jpg"),
        new("estate", "hero.eyebrow", ContentType.Text, "Estate hero eyebrow", "Stazzu La Vigna di Maria"),
        new("estate", "hero.title", ContentType.Text, "Estate hero title", "A slower stay in the heart of Gallura"),
        new("estate", "hero.text", ContentType.Text, "Estate hero description", "A traditional Sardinian country house surrounded by vineyards, Mediterranean gardens and the granite landscape of northern Sardinia."),
        new("estate", "story.eyebrow", ContentType.Text, "Story eyebrow", "A home among the vines"),
        new("estate", "story.title", ContentType.Text, "Story title", "Rooted in the landscape"),
        new("estate", "story.text1", ContentType.Text, "Story paragraph 1", "The stazzu is a traditional Sardinian country house, tucked into the enchanting landscape of Gallura. Across the estate, two small vineyards follow the rhythm of the seasons, alongside lush gardens, fragrant Mediterranean plants, sunny terraces and a small woodland of granite rocks."),
        new("estate", "story.text2", ContentType.Text, "Story paragraph 2", "The name La Vigna di Maria recalls a small statue of Mary found in one of the granite caves on the property."),
        new("estate", "gallery.image.1", ContentType.Image, "Estate gallery photo 1", "images/home/estate.jpg"),
        new("estate", "gallery.image.2", ContentType.Image, "Estate gallery photo 2", "images/home/estate-2.jpg"),
        new("estate", "gallery.image.3", ContentType.Image, "Estate gallery photo 3", "images/home/estate-3.jpg"),
        new("estate", "gallery.image.4", ContentType.Image, "Estate gallery photo 4", "images/home/estate-4.jpg"),
        new("estate", "gallery.image.5", ContentType.Image, "Estate gallery photo 5", "images/home/estate-5.jpg"),
        new("estate", "details.eyebrow", ContentType.Text, "Details eyebrow", "The little details"),
        new("estate", "details.title", ContentType.Text, "Details title", "Comfort, naturally"),
        new("estate", "details.text", ContentType.Text, "Details description", "Thoughtful comforts meet the calm, authentic character of a Gallurese country home."),
        new("estate", "highlights.1.title", ContentType.Text, "Highlight 1 title", "Two small vineyards"),
        new("estate", "highlights.1.text", ContentType.Text, "Highlight 1 description", "Vines that follow the rhythm of the seasons."),
        new("estate", "highlights.2.title", ContentType.Text, "Highlight 2 title", "Gardens & terraces"),
        new("estate", "highlights.2.text", ContentType.Text, "Highlight 2 description", "Lush gardens, fragrant Mediterranean flora and sunny terraces."),
        new("estate", "highlights.3.title", ContentType.Text, "Highlight 3 title", "Granite woodland"),
        new("estate", "highlights.3.text", ContentType.Text, "Highlight 3 description", "A tiny woodland with granite rocks and caves, made for a quiet moment."),
        new("estate", "highlights.4.title", ContentType.Text, "Highlight 4 title", "Considered comfort"),
        new("estate", "highlights.4.text", ContentType.Text, "Highlight 4 description", "Luxury rooms with 180 by 210 cm beds, fine bed linen and natural-stone-finish bathrooms."),
        new("estate", "surroundings.eyebrow", ContentType.Text, "Surroundings eyebrow", "Just beyond the estate"),
        new("estate", "surroundings.title", ContentType.Text, "Surroundings title", "Discover Tempio Pausania"),
        new("estate", "surroundings.text", ContentType.Text, "Surroundings description", "Explore the granite streets, shady parks and local heritage of this welcoming town in the heart of Gallura."),
        new("estate", "places.1.title", ContentType.Text, "Place 1 title", "The granite old town"),
        new("estate", "places.1.text", ContentType.Text, "Place 1 description", "Wander the historic streets and Piazza San Pietro, home to the Cathedral of San Pietro, Santa Croce and the Oratorio del Rosario."),
        new("estate", "places.2.title", ContentType.Text, "Place 2 title", "Fonte Nuova"),
        new("estate", "places.2.text", ContentType.Text, "Place 2 description", "Follow the shady avenue to the spring and its garden park, where water runs through small basins and waterfalls."),
        new("estate", "places.3.title", ContentType.Text, "Place 3 title", "Local history & culture"),
        new("estate", "places.3.text", ContentType.Text, "Place 3 description", "Discover Tempio's cork-making heritage at the Cork Machine Museum, or visit the small Museo della Stazione and learn about the historic railway."),
        new("estate", "places.4.title", ContentType.Text, "Place 4 title", "The Trenino Verde"),
        new("estate", "places.4.text", ContentType.Text, "Place 4 description", "The historic railway is now known for the Trenino Verde, which winds through the granite mountains and valleys of Gallura."),
        new("estate", "closing.eyebrow", ContentType.Text, "Closing eyebrow", "Your time in Sardinia"),
        new("estate", "closing.title", ContentType.Text, "Closing title", "Make room for slower days."),
        new("estate", "closing.text", ContentType.Text, "Closing description", "Find the room that feels right and start planning your stay among the vines."),

        // Rooms (/rooms)
        new("rooms", "hero.image", ContentType.Image, "Rooms hero photo", "images/home/hero-2-room.jpg"),
        new("rooms", "hero.eyebrow", ContentType.Text, "Rooms hero eyebrow", "Our rooms"),
        new("rooms", "hero.title", ContentType.Text, "Rooms hero title", "Rooms made for slow days"),
        new("rooms", "hero.intro", ContentType.Text, "Rooms hero intro", "Granite walls, linen sheets and the quiet of the vineyards. Every room of the stazzu has its own character."),
        new("rooms", "welcome.emblem", ContentType.Image, "Welcome emblem", "images/logo/emblem.png"),
        new("rooms", "welcome.text", ContentType.Text, "Welcome note", "A stazzu is the traditional granite farmhouse of Gallura. Ours keeps its thick walls and quiet rhythm, and each room was made to feel like a home among the vines."),
        new("rooms", "showcase.eyebrow", ContentType.Text, "Showcase eyebrow", "The rooms"),
        new("rooms", "showcase.title", ContentType.Text, "Showcase title", "Each room, its own character"),
        new("rooms", "stay.eyebrow", ContentType.Text, "Every stay eyebrow", "Every stay"),
        new("rooms", "stay.title", ContentType.Text, "Every stay title", "More than a room"),
        new("rooms", "stay.1.title", ContentType.Text, "Stay feature 1 title", "Gardens & vineyards"),
        new("rooms", "stay.1.text", ContentType.Text, "Stay feature 1 description", "2.4 hectares of gardens and two small vineyards right outside your door."),
        new("rooms", "stay.2.title", ContentType.Text, "Stay feature 2 title", "Granite wood"),
        new("rooms", "stay.2.text", ContentType.Text, "Stay feature 2 description", "A wood with granite rocks and caves, where the statue of Mary was found."),
        new("rooms", "stay.3.title", ContentType.Text, "Stay feature 3 title", "Breakfast on the terrace"),
        new("rooms", "stay.3.text", ContentType.Text, "Stay feature 3 description", "Start the day slowly on the terrace, among the vines."),
        new("rooms", "stay.4.title", ContentType.Text, "Stay feature 4 title", "Close to the coast"),
        new("rooms", "stay.4.text", ContentType.Text, "Stay feature 4 description", "The beaches and the coast are a short drive away."),
        new("rooms", "gallery.eyebrow", ContentType.Text, "Gallery eyebrow", "Gallery"),
        new("rooms", "gallery.title", ContentType.Text, "Gallery title", "A glimpse inside"),
        new("rooms", "all.eyebrow", ContentType.Text, "All rooms eyebrow", "All rooms"),
        new("rooms", "all.title", ContentType.Text, "All rooms title", "Find your room"),

        // Contact (/contact)
        new("contact", "header.eyebrow", ContentType.Text, "Contact eyebrow", "Contact"),
        new("contact", "header.title", ContentType.Text, "Contact page title", "Get in touch"),
        new("contact", "header.message", ContentType.Text, "Contact intro text", "Contact details and an enquiry form will be available here soon."),

        // Reviews (/reviews)
        new("reviews", "header.eyebrow", ContentType.Text, "Reviews eyebrow", "Reviews"),
        new("reviews", "header.title", ContentType.Text, "Reviews page title", "What our guests say"),
        new("reviews", "header.message", ContentType.Text, "Reviews intro text", "Our complete collection of guest reviews will be available here soon."),

        // Legal (/privacy & /terms)
        new("legal", "privacy.eyebrow", ContentType.Text, "Privacy eyebrow", "Information"),
        new("legal", "privacy.title", ContentType.Text, "Privacy statement title", "Privacy statement"),
        new("legal", "privacy.body", ContentType.Text, "Privacy statement content", "The privacy statement will be available here soon."),
        new("legal", "terms.eyebrow", ContentType.Text, "Terms eyebrow", "Information"),
        new("legal", "terms.title", ContentType.Text, "General terms title", "General terms and conditions"),
        new("legal", "terms.body", ContentType.Text, "General terms content", "The general terms and conditions will be available here soon."),

        // Header & Footer (layout)
        new("layout", "brand.emblem", ContentType.Image, "Navbar emblem", "images/logo/emblem.png"),
        new("layout", "brand.logo", ContentType.Image, "Navbar brand logo", "images/logo/la-vigna-di-maria.png"),
        new("layout", "footer.facebook", ContentType.Text, "Facebook URL", "#"),
        new("layout", "footer.instagram", ContentType.Text, "Instagram URL", "#"),
        new("layout", "footer.tiktok", ContentType.Text, "TikTok URL", "#"),
        new("layout", "footer.cin", ContentType.Text, "CIN code", "IT090036C2000U5607"),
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
