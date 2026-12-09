namespace Rise.Shared.RoomTypes;

/// <summary>
/// room type data sent from the server to the client
/// </summary>
public static class RoomTypeDto
{
    /// <summary>
    /// one row of the admin room types page, with what the edit form needs
    /// </summary>
    public class Index
    {
        /// <summary>
        /// id of the room type in the database
        /// </summary>
        public required int Id { get; set; }

        /// <summary>
        /// name of the type, for example deluxe room
        /// </summary>
        public required string Name { get; set; }

        /// <summary>
        /// what the type offers, null when empty
        /// </summary>
        public string? Description { get; set; }

        /// <summary>how many guests can sleep in one room of this type</summary>
        public required int MaxGuests { get; set; }

        /// <summary>
        /// false when the type is closed for sale, its rooms are then hidden from the guests
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// numbers of the physical rooms of this type, for example 101, empty when no room uses it
        /// </summary>
        public IReadOnlyList<string> RoomNumbers { get; set; } = [];
    }

    /// <summary>
    /// one room type with the values of its edit form
    /// </summary>
    public class Edit
    {
        /// <summary>
        /// id of the room type in the database
        /// </summary>
        public required int Id { get; set; }

        /// <summary>
        /// name of the type, for example deluxe room
        /// </summary>
        public required string Name { get; set; }

        /// <summary>
        /// what the type offers, null when empty
        /// </summary>
        public string? Description { get; set; }

        /// <summary>how many guests can sleep in one room of this type</summary>
        public required int MaxGuests { get; set; }

        /// <summary>floor area in square meters, null when unknown</summary>
        public int? SizeInSquareMeters { get; set; }

        /// <summary>for example garden view, null when unknown</summary>
        public string? View { get; set; }

        /// <summary>occupancy, pet and cot rules, null when empty</summary>
        public string? Policies { get; set; }

        /// <summary>image paths in display order, without the deleted photos</summary>
        public IReadOnlyList<string> PhotoUrls { get; set; } = [];

        /// <summary>
        /// ids of the assigned amenities, also the inactive ones
        /// </summary>
        public IReadOnlyList<int> AmenityIds { get; set; } = [];

        /// <summary>
        /// beds per language code, only the languages that have a text
        /// </summary>
        public IReadOnlyDictionary<string, string> BedConfigurations { get; set; } = new Dictionary<string, string>();

        /// <summary>
        /// name, description, view and policies per language code other than english, only the languages that have a text
        /// </summary>
        public IReadOnlyDictionary<string, Texts> Translations { get; set; } = new Dictionary<string, Texts>();
    }

    /// <summary>
    /// texts of a room type in one language, an empty one shows the english text to the guest
    /// </summary>
    public class Texts
    {
        /// <summary>name, eg Deluxe kamer</summary>
        public string? Name { get; set; }

        /// <summary>what the type offers</summary>
        public string? Description { get; set; }

        /// <summary>eg tuinzicht</summary>
        public string? View { get; set; }

        /// <summary>occupancy, pet and cot rules</summary>
        public string? Policies { get; set; }
    }
}
