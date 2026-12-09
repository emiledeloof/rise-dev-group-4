using Rise.Shared.Common;

namespace Rise.Shared.RoomTypes;

/// <summary>
/// requests sent by the admin room types page
/// </summary>
public static partial class RoomTypeRequest
{
    /// <summary>
    /// fields of the create and edit forms, written once for both
    /// </summary>
    public abstract class Form
    {
        /// <summary>
        /// name of the type, for example deluxe room
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// what the type offers, can stay empty
        /// </summary>
        public string? Description { get; set; }

        /// <summary>how many guests can sleep in one room of this type</summary>
        // most rooms of the estate sleep two
        public int MaxGuests { get; set; } = 2;

        /// <summary>floor area in square meters, empty when unknown</summary>
        public int? SizeInSquareMeters { get; set; }

        /// <summary>for example garden view, can stay empty</summary>
        public string? View { get; set; }

        /// <summary>occupancy, pet and cot rules shown to the guest, can stay empty</summary>
        public string? Policies { get; set; }

        /// <summary>image paths in display order, the first one is the photo of the room card</summary>
        public List<string> PhotoUrls { get; set; } = [];

        /// <summary>
        /// ids of the active amenities the admin ticked, the inactive ones already assigned are kept by the server
        /// </summary>
        public List<int> AmenityIds { get; set; } = [];

        /// <summary>
        /// beds per language code, eg 2 single beds, an empty text means no translation
        /// </summary>
        public Dictionary<string, string?> BedConfigurations { get; set; } = [];

        /// <summary>
        /// name, description, view and policies per language code other than english, empty texts mean no translation
        /// </summary>
        public Dictionary<string, RoomTypeDto.Texts> Translations { get; set; } = [];
    }

    /// <summary>
    /// rules shared by the create and edit forms
    /// </summary>
    // * abstract so fastendpoints only picks the validators of the real requests
    public abstract class FormValidator<TForm> : AbstractValidator<TForm> where TForm : Form
    {
        /// <summary>
        /// same limits as the room type table
        /// </summary>
        protected FormValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty()
                .WithMessage("Room type name is required.")
                .MaximumLength(100)
                .WithMessage("Room type name cannot exceed 100 characters.");

            RuleFor(x => x.Description)
                .MaximumLength(1000)
                .WithMessage("Description cannot exceed 1000 characters.");

            RuleFor(x => x.MaxGuests)
                .GreaterThanOrEqualTo(1)
                .WithMessage("A room type must sleep at least 1 guest.");

            RuleFor(x => x.SizeInSquareMeters)
                .GreaterThan(0)
                .When(x => x.SizeInSquareMeters is not null)
                .WithMessage("The size must be more than 0 m².");

            RuleFor(x => x.View)
                .MaximumLength(100)
                .WithMessage("View cannot exceed 100 characters.");

            RuleFor(x => x.Policies)
                .MaximumLength(4000)
                .WithMessage("Policies cannot exceed 4000 characters.");

            // same limit as the url column of the photo table
            RuleForEach(x => x.PhotoUrls)
                .MaximumLength(4000)
                .WithMessage("A photo path cannot exceed 4000 characters.");

            RuleFor(x => x.AmenityIds)
                .Must(ids => ids.All(id => id > 0) && ids.Distinct().Count() == ids.Count)
                .WithMessage("The amenities are not valid.");

            RuleFor(x => x.BedConfigurations)
                .Must(beds => beds.Keys.All(Languages.IsSupported))
                .WithMessage("Only the languages of the site can be used.")
                .Must(beds => beds.Values.All(bed => bed is null || bed.Trim().Length <= 100))
                .WithMessage("A bed configuration cannot exceed 100 characters.");

            // same limits as the english texts above
            RuleFor(x => x.Translations)
                .Must(texts => texts.Keys.All(language => Languages.IsSupported(language) && language != Languages.Default))
                .WithMessage("Only the other languages of the site can be translated.")
                .Must(texts => texts.Values.All(t => Fits(t.Name, 100) && Fits(t.Description, 1000) && Fits(t.View, 100) && Fits(t.Policies, 4000)))
                .WithMessage("A translation is too long: name and view 100, description 1000, policies 4000 characters at most.");
        }

        private static bool Fits(string? text, int max) => text is null || text.Trim().Length <= max;
    }

    /// <summary>
    /// new room type, sent when the admin saves the create form
    /// </summary>
    public class Create : Form
    {
        /// <summary>
        /// checked on the client for feedback, then again on the server
        /// </summary>
        public class Validator : FormValidator<Create>
        {
        }
    }
}

/// <summary>
/// answers of the room type endpoints
/// </summary>
public static partial class RoomTypeResponse
{
    /// <summary>
    /// the room type that was just created
    /// </summary>
    public class Create
    {
        /// <summary>
        /// id given by the database
        /// </summary>
        public required int Id { get; set; }

        /// <summary>
        /// name as saved, trimmed by the domain
        /// </summary>
        public required string Name { get; set; }
    }
}
