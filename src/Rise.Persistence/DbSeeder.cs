using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Rise.Domain.Admins;
using Rise.Domain.Bookings;
using Rise.Domain.Contact;
using Rise.Domain.ExtraServices;
using Rise.Domain.Common;
using Rise.Domain.Guests;
using Rise.Domain.Reviews;
using Rise.Domain.Rooms;
using Rise.Persistence.Seeding;
using Rise.Persistence.Seeding.EmailTemplates;

namespace Rise.Persistence;
/// <summary>
/// Seeds the database
/// </summary>
/// <param name="dbContext"></param>
/// <param name="roleManager"></param>
/// <param name="userManager"></param>
/// <param name="configuration">Provides the admin credentials (Database:Admin:Email / Database:Admin:Password).</param>
public class DbSeeder(ApplicationDbContext dbContext, RoleManager<IdentityRole> roleManager, UserManager<IdentityUser> userManager, IConfiguration configuration)
{
    private string AdminEmail => RequiredSetting("Database:Admin:Email");

    /// <summary>
    /// Seeds the static data the customer needs from day one, optionally followed by the demo data.
    /// </summary>
    /// <param name="includeDemoData">true in Development: also adds the fake guests and bookings.</param>
    public async Task SeedAsync(bool includeDemoData)
    {
        // static data: roles, admin, the real rooms, the extra services and the email templates
        await RolesAsync();
        await UsersAsync();
        await AdminsAsync();
        await RoomsAsync();
        await ExtraServicesAsync();
        await EmailTemplatesAsync();
        await ContentEntriesAsync();

        if (!includeDemoData)
            return;

        // demo data for development only
        await GuestsAsync();
        await BookingsAsync();
        await ContactRequestsAsync();
        await ReviewsAsync();
    }

    // no default: an environment that seeds must supply its own admin credentials
    private string RequiredSetting(string key)
    {
        var value = configuration[key];
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"Set {key} to seed the admin user.");
        return value;
    }

    private async Task RolesAsync()
    {
        if (dbContext.Roles.Any())
            return;

        await roleManager.CreateAsync(new IdentityRole("Administrator"));
    }

    private async Task UsersAsync()
    {
        if (dbContext.Users.Any())
            return;

        await dbContext.Roles.ToListAsync();

        var admin = new IdentityUser
        {
            UserName = AdminEmail,
            Email = AdminEmail,
            EmailConfirmed = true,
        };
        var result = await userManager.CreateAsync(admin, RequiredSetting("Database:Admin:Password"));
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(e => e.Description)));

        await userManager.AddToRoleAsync(admin, "Administrator");
        await dbContext.SaveChangesAsync();
    }

    private async Task AdminsAsync()
    {
        if (dbContext.Admins.Any())
            return;

        var adminAccount = await userManager.FindByEmailAsync(AdminEmail);

        if (adminAccount is null)
            return;

        dbContext.Admins.Add(new Admin(adminAccount.Id));
        await dbContext.SaveChangesAsync();
    }

    private async Task RoomsAsync()
    {
        if (dbContext.Rooms.Any())
            return;

        // the 3 real rooms of the estate, texts and photos from the current booking site
        // photos in Rise.Client/wwwroot/images/rooms, the 1st photo is the one on the room card
        // 2 rates per room type, non refundable first, the seeded bookings below use Rates[0]
        // deluxe non refundable price = "from" price of the current booking site
        // ! refundable prices are placeholders, a bit above the non refundable one
        // TODO: real standard room price and real refundable prices from the client, asked to the BAs
        // one type per room for now, the estate has 3 different rooms
        // the texts, capacity, policies and photos belong to the type, the room only has its number and its rates
        var standardType = new RoomType("Standard Room",
            "Twin room with a private bathroom with shower, hairdryer and bidet. Air conditioning, Wi-Fi, flat-screen TV, fridge, coffee machine and tea-maker. Breakfast included, baby cot available, non-smoking.");
        var deluxeType = new RoomType("Deluxe Room",
            "Bright room with a California king bed and a high ceiling. Private bathroom with shower, bathrobes, hairdryer and vanity mirror. Air conditioning, central heating, Wi-Fi, flat-screen TV, fridge, coffee machine and tea-maker. Non-smoking.");
        var deluxeBathtubType = new RoomType("Deluxe Room with bathtub",
            "Room with a California king bed, a high ceiling and sound-proofed windows. Private bathroom with bathtub, bathrobes, hairdryer and vanity mirror. Desk, iron, air conditioning, central heating, Wi-Fi, flat-screen TV, fridge, coffee machine and tea-maker. Non-smoking.");

        for (var i = 1; i <= 4; i++)
            standardType.AddPhoto($"images/rooms/standard-room-{i}.jpg");
        for (var i = 1; i <= 5; i++)
            deluxeType.AddPhoto($"images/rooms/deluxe-room-{i}.jpg");
        for (var i = 1; i <= 4; i++)
            deluxeBathtubType.AddPhoto($"images/rooms/deluxe-room-bathtub-{i}.jpg");

        // the standard policy of the client, 100% up to 30 days, 50% up to 7 days, shared by the refundable rates
        var flexible = new RefundPolicy("Flexible", 30, 7, 50);
        // stricter example so the admin sees more than one policy to pick from
        var semiFlexible = new RefundPolicy("Semi-flexible", 14, 3, 25);
        dbContext.RefundPolicies.AddRange(flexible, semiFlexible);

        var standard = new Room("101", standardType);
        // a new rate is non refundable, the name matches
        standardType.AddRate("Non-refundable", 133m, "No refund after booking");
        standardType.AddRate("Refundable", 150m).MakeRefundable(flexible);

        var deluxe = new Room("102", deluxeType);
        deluxeType.AddRate("Non-refundable", 175m, "No refund after booking");
        deluxeType.AddRate("Refundable", 195m).MakeRefundable(flexible);

        var deluxeBathtub = new Room("103", deluxeBathtubType);
        deluxeBathtubType.AddRate("Non-refundable", 175m, "No refund after booking");
        deluxeBathtubType.AddRate("Refundable", 195m).MakeRefundable(flexible);

        // characteristics and amenities taken from the texts above, the beds belong to the room type
        // TODO: size and view from the client, left empty so the page shows no made up values
        SetBeds(standardType, "2 single beds", "2 eenpersoonsbedden", "2 lits simples", "2 Einzelbetten", "2 letti singoli", "2 łóżka pojedyncze");
        foreach (var deluxeKind in new[] { deluxeType, deluxeBathtubType })
            SetBeds(deluxeKind, "California king bed", "Californian kingsize bed", "Lit California King", "California-King-Bett", "Letto California King", "Łóżko California King");

        // pet and cot rules, only what the texts above say, the page already shows the max nb of guests
        // TODO: pet policy and cots for the deluxe rooms from the client
        standardType.Policies = "A baby cot is available on request.\nNon-smoking room.";
        deluxeType.Policies = "Non-smoking room.";
        deluxeBathtubType.Policies = "Non-smoking room.";

        // the texts above in nl, fr, de, it, pl, the english ones stay on the type itself
        string[] nonSmokingRoom = ["Rookvrije kamer.", "Chambre non-fumeur.", "Nichtraucherzimmer.", "Camera per non fumatori.", "Pokój dla niepalących."];
        SetTexts(standardType,
            ["Standaardkamer", "Chambre standard", "Standardzimmer", "Camera standard", "Pokój standardowy"],
            [
                "Twin-kamer met eigen badkamer met douche, haardroger en bidet. Airconditioning, wifi, flatscreen-tv, koelkast, koffiezetapparaat en waterkoker. Ontbijt inbegrepen, babybedje beschikbaar, rookvrij.",
                "Chambre à lits jumeaux avec salle de bains privative avec douche, sèche-cheveux et bidet. Climatisation, Wi-Fi, télévision à écran plat, réfrigérateur, machine à café et bouilloire. Petit-déjeuner inclus, lit bébé disponible, non-fumeur.",
                "Zweibettzimmer mit eigenem Bad mit Dusche, Haartrockner und Bidet. Klimaanlage, WLAN, Flachbild-TV, Kühlschrank, Kaffeemaschine und Wasserkocher. Frühstück inklusive, Babybett verfügbar, Nichtraucherzimmer.",
                "Camera con letti singoli e bagno privato con doccia, asciugacapelli e bidet. Aria condizionata, Wi-Fi, TV a schermo piatto, frigorifero, macchina da caffè e bollitore. Colazione inclusa, culla disponibile, non fumatori.",
                "Pokój z dwoma pojedynczymi łóżkami i prywatną łazienką z prysznicem, suszarką do włosów i bidetem. Klimatyzacja, Wi-Fi, telewizor z płaskim ekranem, lodówka, ekspres do kawy i czajnik. Śniadanie w cenie, łóżeczko dziecięce dostępne, dla niepalących.",
            ],
            [
                "Een babybedje is op aanvraag beschikbaar.\nRookvrije kamer.",
                "Un lit bébé est disponible sur demande.\nChambre non-fumeur.",
                "Ein Babybett ist auf Anfrage erhältlich.\nNichtraucherzimmer.",
                "Una culla è disponibile su richiesta.\nCamera per non fumatori.",
                "Łóżeczko dziecięce jest dostępne na życzenie.\nPokój dla niepalących.",
            ]);
        SetTexts(deluxeType,
            ["Deluxe kamer", "Chambre Deluxe", "Deluxe-Zimmer", "Camera Deluxe", "Pokój Deluxe"],
            [
                "Lichte kamer met een Californian kingsize bed en een hoog plafond. Eigen badkamer met douche, badjassen, haardroger en make-upspiegel. Airconditioning, centrale verwarming, wifi, flatscreen-tv, koelkast, koffiezetapparaat en waterkoker. Rookvrij.",
                "Chambre lumineuse avec un lit California King et un haut plafond. Salle de bains privative avec douche, peignoirs, sèche-cheveux et miroir de maquillage. Climatisation, chauffage central, Wi-Fi, télévision à écran plat, réfrigérateur, machine à café et bouilloire. Non-fumeur.",
                "Helles Zimmer mit California-King-Bett und hoher Decke. Eigenes Bad mit Dusche, Bademänteln, Haartrockner und Schminkspiegel. Klimaanlage, Zentralheizung, WLAN, Flachbild-TV, Kühlschrank, Kaffeemaschine und Wasserkocher. Nichtraucherzimmer.",
                "Camera luminosa con letto California King e soffitto alto. Bagno privato con doccia, accappatoi, asciugacapelli e specchio per il trucco. Aria condizionata, riscaldamento centralizzato, Wi-Fi, TV a schermo piatto, frigorifero, macchina da caffè e bollitore. Non fumatori.",
                "Jasny pokój z łóżkiem California King i wysokim sufitem. Prywatna łazienka z prysznicem, szlafrokami, suszarką do włosów i lusterkiem kosmetycznym. Klimatyzacja, centralne ogrzewanie, Wi-Fi, telewizor z płaskim ekranem, lodówka, ekspres do kawy i czajnik. Dla niepalących.",
            ],
            nonSmokingRoom);
        SetTexts(deluxeBathtubType,
            ["Deluxe kamer met bad", "Chambre Deluxe avec baignoire", "Deluxe-Zimmer mit Badewanne", "Camera Deluxe con vasca da bagno", "Pokój Deluxe z wanną"],
            [
                "Kamer met een Californian kingsize bed, een hoog plafond en geluidsdichte ramen. Eigen badkamer met bad, badjassen, haardroger en make-upspiegel. Bureau, strijkijzer, airconditioning, centrale verwarming, wifi, flatscreen-tv, koelkast, koffiezetapparaat en waterkoker. Rookvrij.",
                "Chambre avec un lit California King, un haut plafond et des fenêtres insonorisées. Salle de bains privative avec baignoire, peignoirs, sèche-cheveux et miroir de maquillage. Bureau, fer à repasser, climatisation, chauffage central, Wi-Fi, télévision à écran plat, réfrigérateur, machine à café et bouilloire. Non-fumeur.",
                "Zimmer mit California-King-Bett, hoher Decke und schallisolierten Fenstern. Eigenes Bad mit Badewanne, Bademänteln, Haartrockner und Schminkspiegel. Schreibtisch, Bügeleisen, Klimaanlage, Zentralheizung, WLAN, Flachbild-TV, Kühlschrank, Kaffeemaschine und Wasserkocher. Nichtraucherzimmer.",
                "Camera con letto California King, soffitto alto e finestre insonorizzate. Bagno privato con vasca da bagno, accappatoi, asciugacapelli e specchio per il trucco. Scrivania, ferro da stiro, aria condizionata, riscaldamento centralizzato, Wi-Fi, TV a schermo piatto, frigorifero, macchina da caffè e bollitore. Non fumatori.",
                "Pokój z łóżkiem California King, wysokim sufitem i dźwiękoszczelnymi oknami. Prywatna łazienka z wanną, szlafrokami, suszarką do włosów i lusterkiem kosmetycznym. Biurko, żelazko, klimatyzacja, centralne ogrzewanie, Wi-Fi, telewizor z płaskim ekranem, lodówka, ekspres do kawy i czajnik. Dla niepalących.",
            ],
            nonSmokingRoom);

        // every seeded rate is either the non refundable or the refundable one, see above
        foreach (var rate in new[] { standardType, deluxeType, deluxeBathtubType }.SelectMany(t => t.Rates))
        {
            string[] names = rate.Name == "Refundable"
                ? ["Terugbetaalbaar", "Remboursable", "Erstattbar", "Rimborsabile", "Zwrotna"]
                : ["Niet-terugbetaalbaar", "Non remboursable", "Nicht erstattbar", "Non rimborsabile", "Bezzwrotna"];
            string?[] conditions = rate.Description is null
                ? [null, null, null, null, null]
                : ["Geen terugbetaling na boeking", "Aucun remboursement après la réservation", "Keine Erstattung nach der Buchung", "Nessun rimborso dopo la prenotazione", "Brak zwrotu po dokonaniu rezerwacji"];
            for (var i = 0; i < names.Length; i++)
                rate.SetTranslation(Language.Supported[i + 1], names[i], conditions[i]);
        }

        // shared amenities, icons from Font Awesome (see css/app.css), names in en, nl, fr, de, it, pl
        var wifi = CreateAmenity("fa-wifi", "Wi-Fi", "Wifi", "Wi-Fi", "WLAN", "Wi-Fi", "Wi-Fi");
        var airConditioning = CreateAmenity("fa-snowflake", "Air conditioning", "Airconditioning", "Climatisation", "Klimaanlage", "Aria condizionata", "Klimatyzacja");
        var heating = CreateAmenity("fa-temperature-high", "Central heating", "Centrale verwarming", "Chauffage central", "Zentralheizung", "Riscaldamento centralizzato", "Centralne ogrzewanie");
        var tv = CreateAmenity("fa-tv", "Flat-screen TV", "Flatscreen-tv", "Télévision à écran plat", "Flachbild-TV", "TV a schermo piatto", "Telewizor z płaskim ekranem");
        var fridge = CreateAmenity("fa-temperature-low", "Fridge", "Koelkast", "Réfrigérateur", "Kühlschrank", "Frigorifero", "Lodówka");
        var coffeeMachine = CreateAmenity("fa-mug-hot", "Coffee machine", "Koffiezetapparaat", "Machine à café", "Kaffeemaschine", "Macchina da caffè", "Ekspres do kawy");
        var teaMaker = CreateAmenity("fa-mug-saucer", "Tea maker", "Waterkoker", "Bouilloire", "Wasserkocher", "Bollitore", "Czajnik");
        var shower = CreateAmenity("fa-shower", "Shower", "Douche", "Douche", "Dusche", "Doccia", "Prysznic");
        var bathtub = CreateAmenity("fa-bath", "Bathtub", "Bad", "Baignoire", "Badewanne", "Vasca da bagno", "Wanna");
        var hairdryer = CreateAmenity("fa-wind", "Hairdryer", "Haardroger", "Sèche-cheveux", "Haartrockner", "Asciugacapelli", "Suszarka do włosów");
        var bathrobes = CreateAmenity("fa-shirt", "Bathrobes", "Badjassen", "Peignoirs", "Bademäntel", "Accappatoi", "Szlafroki");
        var iron = CreateAmenity("fa-shirt", "Iron", "Strijkijzer", "Fer à repasser", "Bügeleisen", "Ferro da stiro", "Żelazko");
        var nonSmoking = CreateAmenity("fa-ban-smoking", "Non-smoking", "Rookvrij", "Non-fumeur", "Nichtraucher", "Non fumatori", "Dla niepalących");

        foreach (var amenity in new[] { wifi, airConditioning, tv, fridge, coffeeMachine, teaMaker, shower, hairdryer, nonSmoking })
            standardType.AddAmenity(amenity);
        foreach (var amenity in new[] { wifi, airConditioning, heating, tv, fridge, coffeeMachine, teaMaker, shower, hairdryer, bathrobes, nonSmoking })
            deluxeType.AddAmenity(amenity);
        foreach (var amenity in new[] { wifi, airConditioning, heating, tv, fridge, coffeeMachine, teaMaker, bathtub, hairdryer, bathrobes, iron, nonSmoking })
            deluxeBathtubType.AddAmenity(amenity);

        dbContext.Rooms.AddRange(standard, deluxe, deluxeBathtub);
        await dbContext.SaveChangesAsync();
    }

    // the texts are given in the order of Language.Supported: en, nl, fr, de, it, pl
    private static Amenity CreateAmenity(string icon, params string[] names)
    {
        var amenity = new Amenity(names[0], icon);
        for (var i = 1; i < names.Length; i++)
            amenity.SetName(Language.Supported[i], names[i]);
        return amenity;
    }

    // the texts are given in the order of Language.Supported without english: nl, fr, de, it, pl
    private static void SetTexts(RoomType roomType, string[] names, string[] descriptions, string[] policies)
    {
        for (var i = 0; i < names.Length; i++)
            roomType.SetTexts(Language.Supported[i + 1], names[i], descriptions[i], null, policies[i]);
    }

    private static void SetBeds(RoomType roomType, params string[] bedConfigurations)
    {
        for (var i = 0; i < bedConfigurations.Length; i++)
            roomType.SetBedConfiguration(Language.Supported[i], bedConfigurations[i]);
    }

    private async Task GuestsAsync()
    {
        if (dbContext.Guests.Any())
            return;

        dbContext.Guests.AddRange(
            new Guest("Jan Janssens", "jan.janssens@example.com", "+32 470 12 34 56",
                new GuestAddress("Koningstraat 12", "Bus 3A", "Belgium")),
            new Guest("Marie Dubois", "marie.dubois@example.com", "+33 6 12 34 56 78",
                new GuestAddress("Rue de Rivoli 50", null, "France")),
            new Guest("Lukas Müller", "lukas.mueller@example.com", "+49 151 23456789",
                new GuestAddress("Hauptstraße 5", "2. Stock", "Germany")));

        await dbContext.SaveChangesAsync();
    }

    // demo reviews only, a real environment gets its reviews from Google (see ReviewSyncService), never made up ones
    // * Direct and not Google, so the demo never looks like real Google reviews
    private async Task ReviewsAsync()
    {
        if (dbContext.Reviews.Any())
            return;

        var today = DateTime.UtcNow.Date; // .Date keeps the utc kind
        dbContext.Reviews.AddRange(
            new Review(ReviewSource.Direct, "Anna", 5, "A quiet, beautiful place among the vines. Breakfast on the terrace every morning was a highlight. We will be back.", today.AddDays(-12), languageCode: "en"),
            new Review(ReviewSource.Direct, "Marc", 5, "Des hôtes chaleureux, un petit-déjeuner superbe et un calme absolu.", today.AddDays(-30), languageCode: "fr"),
            new Review(ReviewSource.Direct, "Sofia", 4, "Perfect base for exploring the coast. The room was spotless, the road to the estate is a bit narrow.", today.AddDays(-45), languageCode: "en"),
            new Review(ReviewSource.Direct, "Lukas", 5, "Wunderschönes Anwesen zwischen Granitfelsen, sehr herzliche Gastgeber.", today.AddDays(-70), languageCode: "de"),
            new Review(ReviewSource.Direct, "Giulia", 5, "Un angolo di pace in Gallura, camere curate e una colazione con prodotti locali.", today.AddDays(-95), languageCode: "it"),
            new Review(ReviewSource.Direct, "Pieter", 4, "Mooie kamers en een prachtige tuin. Een auto is wel nodig.", today.AddDays(-120), languageCode: "nl"),
            new Review(ReviewSource.Direct, "Emma", 3, "Lovely setting, but the Wi-Fi was slow in our room.", today.AddDays(-160), languageCode: "en"),
            new Review(ReviewSource.Direct, "Tomasz", 5, "Cudowne miejsce na odpoczynek, polecam każdemu.", today.AddDays(-200), languageCode: "pl"));

        await dbContext.SaveChangesAsync();
    }

    private async Task BookingsAsync()
    {
        if (dbContext.Bookings.Any())
            return;

        var guests = await dbContext.Guests.OrderBy(x => x.Id).ToListAsync();
        var rooms = await dbContext.Rooms.Include(x => x.RoomType).ThenInclude(x => x.Rates).OrderBy(x => x.Id).ToListAsync();

        // the estate has 3 rooms, rooms[0] standard, rooms[1] deluxe, rooms[2] deluxe with bathtub
        if (guests.Count < 3 || rooms.Count < 3)
            return;

        var paidBooking = new Booking("20261001-0001", guests[0], new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 12), 2);
        paidBooking.AddRoom(rooms[1], rooms[1].RoomType.Rates[0]);
        var paidPayment = paidBooking.AddPayment(2 * rooms[1].RoomType.Rates[0].PricePerNight, "cs_test_seed_0001");
        paidPayment.MarkAsPaid(new DateTime(2026, 10, 1, 14, 30, 0, DateTimeKind.Utc), "in_test_seed_0001", "INV-2026-0001");

        // 3 guests over 2 rooms, a non-refundable and a refundable rate so both policies show on the detail page
        var openBooking = new Booking("20261003-0002", guests[1], new DateOnly(2026, 11, 5), new DateOnly(2026, 11, 8), 3, "nl");
        openBooking.AddRoom(rooms[0], rooms[0].RoomType.Rates[0]);
        openBooking.AddRoom(rooms[2], rooms[2].RoomType.Rates[1]);
        openBooking.AddPayment(3 * (rooms[0].RoomType.Rates[0].PricePerNight + rooms[2].RoomType.Rates[1].PricePerNight), "cs_test_seed_0002");

        var familyBooking = new Booking("20261004-0003", guests[2], new DateOnly(2026, 10, 17), new DateOnly(2026, 10, 20), 2, "de");
        familyBooking.AddRoom(rooms[2], rooms[2].RoomType.Rates[0]);
        var familyPayment = familyBooking.AddPayment(3 * rooms[2].RoomType.Rates[0].PricePerNight, "cs_test_seed_0003");
        familyPayment.MarkAsPaid(new DateTime(2026, 10, 4, 9, 15, 0, DateTimeKind.Utc), "in_test_seed_0003", "INV-2026-0002");
        // used during the stay and still open on the final bill
        // VAT is off in the seeded settings, so the rooms have 0 % VAT and only these lines carry VAT
        familyBooking.AddBillLine("Minibar", 3, 6.50m, 22m);
        familyBooking.AddBillLine("Guided vineyard tour", 2, 45m, 22m);
        // the minibar was paid in cash at the desk, the tour is still open
        familyBooking.RecordPayment(19.50m, PaymentMethod.Cash, new DateTime(2026, 10, 18, 19, 45, 0, DateTimeKind.Utc), "Receipt 0042");

        // Deposit is paid, the remaining amount is still open.
        var suiteBooking = new Booking("20261005-0004", guests[0], new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 27), 2);
        suiteBooking.AddRoom(rooms[0], rooms[0].RoomType.Rates[1]);
        var deposit = suiteBooking.AddPayment(300m, "cs_test_seed_0004");
        deposit.MarkAsPaid(new DateTime(2026, 10, 5, 11, 0, 0, DateTimeKind.Utc), "in_test_seed_0004", "INV-2026-0003");
        suiteBooking.AddPayment(4 * rooms[0].RoomType.Rates[1].PricePerNight - 300m, "cs_test_seed_0005");

        var shortBooking = new Booking("20261006-0005", guests[1], new DateOnly(2026, 10, 24), new DateOnly(2026, 10, 25), 1, "fr");
        shortBooking.AddRoom(rooms[1], rooms[1].RoomType.Rates[0]);
        var shortPayment = shortBooking.AddPayment(rooms[1].RoomType.Rates[0].PricePerNight, "cs_test_seed_0006");
        shortPayment.MarkAsPaid(new DateTime(2026, 10, 6, 18, 45, 0, DateTimeKind.Utc), "in_test_seed_0006", "INV-2026-0004");

        // Paid on the refundable rate, then cancelled by the guest with a full refund.
        var cancelledBooking = new Booking("20261007-0006", guests[2], new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 23), 2);
        cancelledBooking.AddRoom(rooms[1], rooms[1].RoomType.Rates[1]);
        var cancelledPayment = cancelledBooking.AddPayment(3 * rooms[1].RoomType.Rates[1].PricePerNight, "cs_test_seed_0007");
        cancelledPayment.MarkAsPaid(new DateTime(2026, 10, 7, 10, 20, 0, DateTimeKind.Utc), "in_test_seed_0007", "INV-2026-0005");
        cancelledBooking.CancelRooms(
            [new RoomCancellation(cancelledBooking.Rooms[0], cancelledBooking.PaidAmount)],
            new DateTime(2026, 10, 12, 16, 5, 0, DateTimeKind.Utc),
            "Guest asked to cancel by phone, flight was cancelled");
        // the admin already paid the refund back, so this booking shows as refunded
        cancelledBooking.RecordRefundPayment(
            cancelledBooking.Rooms[0],
            new DateOnly(2026, 10, 13),
            cancelledBooking.PaidAmount,
            "Refunded in the Stripe dashboard");

        // Paid for 2 rooms with different policies, the refundable room is cancelled and the other one stays booked.
        // its refund isn't paid back yet, so this booking shows as refund pending
        var partlyCancelledBooking = new Booking("20261008-0007", guests[0], new DateOnly(2027, 2, 12), new DateOnly(2027, 2, 15), 2);
        partlyCancelledBooking.AddRoom(rooms[0], rooms[0].RoomType.Rates[0]);
        var cancelledRoom = partlyCancelledBooking.AddRoom(rooms[2], rooms[2].RoomType.Rates[1]);
        var partlyCancelledPayment = partlyCancelledBooking.AddPayment(3 * (rooms[0].RoomType.Rates[0].PricePerNight + rooms[2].RoomType.Rates[1].PricePerNight), "cs_test_seed_0008");
        partlyCancelledPayment.MarkAsPaid(new DateTime(2026, 10, 8, 12, 0, 0, DateTimeKind.Utc), "in_test_seed_0008", "INV-2026-0006");
        partlyCancelledBooking.CancelRooms(
            [new RoomCancellation(cancelledRoom, cancelledRoom.TotalPrice)],
            new DateTime(2026, 10, 20, 9, 30, 0, DateTimeKind.Utc),
            "One of the two couples can no longer travel");

        dbContext.Bookings.AddRange(paidBooking, openBooking, familyBooking, suiteBooking, shortBooking, cancelledBooking, partlyCancelledBooking);
        await dbContext.SaveChangesAsync();
    }

    // the texts of nl, fr, de, it, pl, in the order of Language.Supported after english
    private static void Translate(ExtraService service, string[] names, string[] descriptions)
    {
        for (var i = 0; i < names.Length; i++)
            service.SetTranslation(Language.Supported[i + 1], names[i], descriptions[i]);
    }

    private async Task ExtraServicesAsync()
    {
        if (dbContext.ExtraServices.Any())
            return;

        var breakfast = new ExtraService(
            "Breakfast",
            15m,
            ChargeCadence.PerNight,
            isPerPerson: true,
            "Fresh buffet breakfast with local pastries, juices, coffee, and cooked options.",
            // food served by the guesthouse has the reduced Italian rate
            vatPercentage: 10m);

        var extraCleaning = new ExtraService(
            "Extra Cleaning",
            45m,
            ChargeCadence.Once,
            isPerPerson: false,
            "Deep cleaning service requested during the stay.",
            vatPercentage: 22m);

        var bikeRental = new ExtraService(
            "Bicycle Rental",
            12m,
            ChargeCadence.PerNight,
            isPerPerson: true,
            "City bicycle rental per day.",
            vatPercentage: 22m);

        // names and descriptions in nl, fr, de, it, pl
        Translate(breakfast,
            ["Ontbijt", "Petit-déjeuner", "Frühstück", "Colazione", "Śniadanie"],
            ["Vers ontbijtbuffet met lokaal gebak, sappen, koffie en warme gerechten.",
             "Buffet de petit-déjeuner frais avec viennoiseries locales, jus, café et plats chauds.",
             "Frisches Frühstücksbuffet mit lokalem Gebäck, Säften, Kaffee und warmen Speisen.",
             "Colazione a buffet con dolci locali, succhi, caffè e piatti caldi.",
             "Świeże śniadanie w formie bufetu z lokalnymi wypiekami, sokami, kawą i daniami na ciepło."]);
        Translate(extraCleaning,
            ["Extra schoonmaak", "Ménage supplémentaire", "Zusätzliche Reinigung", "Pulizia extra", "Dodatkowe sprzątanie"],
            ["Grondige schoonmaak op aanvraag tijdens het verblijf.",
             "Ménage approfondi sur demande pendant le séjour.",
             "Gründliche Reinigung auf Wunsch während des Aufenthalts.",
             "Pulizia approfondita su richiesta durante il soggiorno.",
             "Gruntowne sprzątanie na życzenie w trakcie pobytu."]);
        Translate(bikeRental,
            ["Fietsverhuur", "Location de vélos", "Fahrradverleih", "Noleggio bici", "Wypożyczenie roweru"],
            ["Stadsfiets te huur per dag.",
             "Location de vélo de ville à la journée.",
             "Stadtfahrrad zur Miete pro Tag.",
             "Noleggio di bicicletta da città al giorno.",
             "Wypożyczenie roweru miejskiego na dzień."]);

        dbContext.ExtraServices.AddRange(breakfast, extraCleaning, bikeRental);
        await dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Adds the templates and the languages of them that are not there yet, what the admin already edited stays as it is.
    /// </summary>
    public async Task EmailTemplatesAsync()
    {
        // per key and language, a database that was seeded before still gets the templates and translations added later
        var existing = await dbContext.EmailTemplates.ToListAsync();

        foreach (var template in DefaultEmailTemplates.All())
        {
            var stored = existing.SingleOrDefault(x => x.Key == template.Key);
            if (stored is null)
            {
                dbContext.EmailTemplates.Add(template);
                continue;
            }

            foreach (var translation in template.Translations.Where(t => !stored.HasTranslation(t.Language)))
                stored.SetTranslation(translation.Language, translation.Subject, translation.Body);
        }

        await dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Seeds default English content entries that are not yet in the database, preserving any admin edits.
    /// </summary>
    public async Task ContentEntriesAsync()
    {
        var existingKeys = await dbContext.ContentEntries
            .Where(x => !x.IsDeleted && x.Language == Language.Default)
            .Select(x => new { x.PageKey, x.FieldKey })
            .ToListAsync();

        var existingSet = existingKeys
            .Select(x => $"{x.PageKey}:{x.FieldKey}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var toAdd = DefaultContentEntries.Fields
            .Where(f => !existingSet.Contains($"{f.PageKey}:{f.FieldKey}"))
            .Select(f => new Rise.Domain.Content.ContentEntry(
                f.PageKey,
                f.FieldKey,
                Language.Default,
                f.Type,
                f.DefaultValue))
            .ToList();

        if (toAdd.Count > 0)
        {
            dbContext.ContentEntries.AddRange(toAdd);
            await dbContext.SaveChangesAsync();
        }

        await ContentTranslationsAsync();
    }

    /// <summary>
    /// Seeds the shipped translations of the default texts, once per language and field.
    /// </summary>
    private async Task ContentTranslationsAsync()
    {
        // ! deleted rows count too: a translation the admin removed must not come back at the next deploy
        var everSeeded = (await dbContext.ContentEntries
                .Where(x => x.Language != Language.Default)
                .Select(x => x.PageKey + ":" + x.FieldKey + ":" + x.Language)
                .ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var toAdd = DefaultContentTranslations.All
            .Where(t => !everSeeded.Contains($"{t.PageKey}:{t.FieldKey}:{t.Language}"))
            .Select(t => new Rise.Domain.Content.ContentEntry(
                t.PageKey,
                t.FieldKey,
                t.Language,
                Rise.Domain.Content.ContentType.Text,
                t.Value))
            .ToList();

        if (toAdd.Count == 0)
            return;

        dbContext.ContentEntries.AddRange(toAdd);
        await dbContext.SaveChangesAsync();
    }

    private async Task ContactRequestsAsync()
    {
        if (dbContext.ContactRequests.Any())
            return;

        dbContext.ContactRequests.AddRange(
            new ContactRequest(
                "Claire Laurent",
                "claire.laurent@example.com",
                "Late arrival possibility",
                "Hello, our flight lands in Olbia around 21:30. Would a late check-in be possible in September?",
                "+33 6 45 78 90 12"),
            new ContactRequest(
                "Matteo Conti",
                "matteo.conti@example.com",
                "Gluten-free breakfast",
                "Good morning, one guest in our party is coeliac. Can gluten-free options be arranged for breakfast?"),
            new ContactRequest(
                "Emma De Vries",
                "emma.devries@example.com",
                "Airport transfer & parking",
                "Do you offer private parking on the estate for guests arriving with a rental car from Alghero?",
                "+31 6 12 34 56 78"));

        await dbContext.SaveChangesAsync();
    }
}
