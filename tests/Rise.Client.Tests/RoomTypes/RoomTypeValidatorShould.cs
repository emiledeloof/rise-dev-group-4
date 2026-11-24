using Rise.Shared.RoomTypes;
using Shouldly;

namespace Rise.Client.RoomTypes;

public class RoomTypeValidatorShould
{
    [Fact]
    public void AcceptAValidCreateRequest()
    {
        var result = new RoomTypeRequest.Create.Validator().Validate(new RoomTypeRequest.Create { Name = "Deluxe Room" });

        result.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RefuseAnEmptyName(string name)
    {
        var result = new RoomTypeRequest.Create.Validator().Validate(new RoomTypeRequest.Create { Name = name });

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RefuseATooLongName()
    {
        var result = new RoomTypeRequest.Create.Validator().Validate(new RoomTypeRequest.Create { Name = new string('a', 101) });

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RefuseAnEditWithoutId()
    {
        var result = new RoomTypeRequest.Edit.Validator().Validate(new RoomTypeRequest.Edit { Name = "Deluxe Room" });

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RefuseTheSameAmenityTwice()
    {
        var result = new RoomTypeRequest.Create.Validator().Validate(new RoomTypeRequest.Create { Name = "Deluxe Room", AmenityIds = [1, 1] });

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RefuseABedConfigurationInAnUnknownLanguage()
    {
        var result = new RoomTypeRequest.Create.Validator().Validate(new RoomTypeRequest.Create
        {
            Name = "Deluxe Room",
            BedConfigurations = new() { ["es"] = "Cama doble" },
        });

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RefuseATooLongBedConfiguration()
    {
        var result = new RoomTypeRequest.Create.Validator().Validate(new RoomTypeRequest.Create
        {
            Name = "Deluxe Room",
            BedConfigurations = new() { ["en"] = new string('a', 101) },
        });

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RefuseARoomTypeForZeroGuests()
    {
        var result = new RoomTypeRequest.Create.Validator().Validate(new RoomTypeRequest.Create { Name = "Deluxe Room", MaxGuests = 0 });

        result.Errors.ShouldContain(e => e.ErrorMessage == "A room type must sleep at least 1 guest.");
    }

    [Fact]
    public void RefuseASizeOfZero()
    {
        var result = new RoomTypeRequest.Create.Validator().Validate(new RoomTypeRequest.Create { Name = "Deluxe Room", SizeInSquareMeters = 0 });

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public void AcceptAnUnknownSize()
    {
        var result = new RoomTypeRequest.Create.Validator().Validate(new RoomTypeRequest.Create { Name = "Deluxe Room", SizeInSquareMeters = null });

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void RefuseATooLongPhotoPath()
    {
        var request = new RoomTypeRequest.Create { Name = "Deluxe Room", PhotoUrls = [new string('a', 4001)] };

        var result = new RoomTypeRequest.Create.Validator().Validate(request);

        result.Errors.ShouldContain(e => e.ErrorMessage == "A photo path cannot exceed 4000 characters.");
    }
}
