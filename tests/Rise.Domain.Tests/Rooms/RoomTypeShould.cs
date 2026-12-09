using Rise.Domain.Rooms;

namespace Rise.Domain.Tests.Rooms;

public class RoomTypeShould
{
    [Fact]
    public void BeCreatedWithATrimmedName()
    {
        var roomType = new RoomType("  Deluxe Room  ", "Big bed");

        roomType.Name.ShouldBe("Deluxe Room");
        roomType.Description.ShouldBe("Big bed");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NotBeCreatedWithAnInvalidName(string? name)
    {
        Action act = () => new RoomType(name!);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void StoreAnEmptyDescriptionAsNull()
    {
        var roomType = new RoomType("Deluxe Room", "   ");

        roomType.Description.ShouldBeNull();
    }

    [Fact]
    public void BeLinkedToARoom()
    {
        var roomType = new RoomType("Deluxe Room");
        var room = new Room("102", roomType);

        room.RoomType.ShouldBe(roomType);
    }

    [Fact]
    public void HaveNoAmenitiesAndNoBedConfigurationByDefault()
    {
        var roomType = new RoomType("Deluxe Room");

        roomType.Amenities.ShouldBeEmpty();
        roomType.BedConfigurationIn("en").ShouldBeNull();
    }

    [Fact]
    public void AddAnAmenity()
    {
        var roomType = new RoomType("Deluxe Room");
        var wifi = new Amenity("Wi-Fi", "fa-wifi");

        roomType.AddAmenity(wifi);

        roomType.Amenities.ShouldHaveSingleItem().ShouldBe(wifi);
    }

    [Fact]
    public void NotAddTheSameAmenityTwice()
    {
        var roomType = new RoomType("Deluxe Room");
        var wifi = new Amenity("Wi-Fi", "fa-wifi");

        roomType.AddAmenity(wifi);
        roomType.AddAmenity(wifi);

        roomType.Amenities.ShouldHaveSingleItem();
    }

    [Fact]
    public void OfferExactlyTheReplacedAmenities()
    {
        var wifi = new Amenity("Wi-Fi", "fa-wifi");
        var tv = new Amenity("Flat-screen TV", "fa-tv");
        var bathtub = new Amenity("Bathtub", "fa-bath");
        var roomType = new RoomType("Deluxe Room");
        roomType.AddAmenity(wifi);
        roomType.AddAmenity(tv);

        roomType.ReplaceAmenities([tv, bathtub, bathtub]);

        roomType.Amenities.ShouldBe([tv, bathtub]);
    }

    [Fact]
    public void ShowTheBedConfigurationInTheAskedLanguage()
    {
        var roomType = new RoomType("Standard Room");
        roomType.SetBedConfiguration("en", "  2 single beds  ");
        roomType.SetBedConfiguration("nl", "2 eenpersoonsbedden");

        roomType.BedConfigurationIn("en").ShouldBe("2 single beds");
        roomType.BedConfigurationIn("NL").ShouldBe("2 eenpersoonsbedden");
    }

    [Fact]
    public void FallBackToTheDefaultLanguageForAMissingBedConfiguration()
    {
        var roomType = new RoomType("Standard Room");
        roomType.SetBedConfiguration("en", "2 single beds");

        roomType.BedConfigurationIn("fr").ShouldBe("2 single beds");
    }

    [Fact]
    public void RemoveABedConfigurationSetToEmpty()
    {
        var roomType = new RoomType("Standard Room");
        roomType.SetBedConfiguration("de", "2 Einzelbetten");

        roomType.SetBedConfiguration("de", "  ");

        roomType.Translations.ShouldBeEmpty();
    }

    [Fact]
    public void RefuseABedConfigurationInAnUnsupportedLanguage()
    {
        var roomType = new RoomType("Standard Room");

        Action act = () => roomType.SetBedConfiguration("es", "2 camas");

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void SleepTwoGuestsByDefault()
    {
        var roomType = new RoomType("Deluxe Room");

        roomType.MaxGuests.ShouldBe(RoomType.DefaultMaxGuests);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NotBeCreatedWithInvalidMaxGuests(int maxGuests)
    {
        Action act = () => new RoomType("Deluxe Room", maxGuests: maxGuests);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void HaveNoCharacteristicsAndNoPhotosByDefault()
    {
        var roomType = new RoomType("Deluxe Room");

        roomType.SizeInSquareMeters.ShouldBeNull();
        roomType.View.ShouldBeNull();
        roomType.Policies.ShouldBeNull();
        roomType.Photos.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void NotAcceptAnInvalidSize(int size)
    {
        var roomType = new RoomType("Deluxe Room");

        Action act = () => roomType.SizeInSquareMeters = size;

        act.ShouldThrow<ArgumentException>();
    }

    /// <summary>an empty text is stored as unknown, so the page shows no blank value</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void StoreAnEmptyViewAndEmptyPoliciesAsUnknown(string? value)
    {
        var roomType = new RoomType("Deluxe Room")
        {
            View = value,
            Policies = value,
        };

        roomType.View.ShouldBeNull();
        roomType.Policies.ShouldBeNull();
    }

    [Fact]
    public void TrimThePolicies()
    {
        var roomType = new RoomType("Deluxe Room")
        {
            Policies = "  No pets allowed.  ",
        };

        roomType.Policies.ShouldBe("No pets allowed.");
    }

    [Fact]
    public void AddAPhoto()
    {
        var roomType = new RoomType("Deluxe Room");

        var photo = roomType.AddPhoto("images/rooms/deluxe-room-1.jpg");

        roomType.Photos.ShouldHaveSingleItem().ShouldBe(photo);
        photo.Position.ShouldBe(0);
        photo.Url.ShouldBe("images/rooms/deluxe-room-1.jpg");
        photo.RoomType.ShouldBe(roomType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("")]
    public void NotAddAPhotoWithAnInvalidUrl(string? url)
    {
        var roomType = new RoomType("Deluxe Room");

        Action act = () => roomType.AddPhoto(url!);

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void FollowTheOrderOfTheListWhenReplacingThePhotos()
    {
        var roomType = new RoomType("Deluxe Room");
        var kept = roomType.AddPhoto("images/rooms/deluxe-room-1.jpg");
        roomType.AddPhoto("images/rooms/deluxe-room-2.jpg");

        roomType.ReplacePhotos(["images/rooms/deluxe-room-3.jpg", " images/rooms/deluxe-room-1.jpg "]);

        roomType.Photos.Select(p => p.Url).ShouldBe(["images/rooms/deluxe-room-3.jpg", "images/rooms/deluxe-room-1.jpg"]);
        roomType.Photos.Select(p => p.Position).ShouldBe([0, 1]);
        // same object, so the database keeps the row instead of creating a new one
        roomType.Photos[1].ShouldBeSameAs(kept);
    }

    [Fact]
    public void IgnoreEmptyAndDuplicatePhotosWhenReplacingThem()
    {
        var roomType = new RoomType("Deluxe Room");

        roomType.ReplacePhotos(["images/rooms/deluxe-room-1.jpg", "", "   ", "images/rooms/deluxe-room-1.jpg"]);

        roomType.Photos.ShouldHaveSingleItem().Url.ShouldBe("images/rooms/deluxe-room-1.jpg");
    }

    [Fact]
    public void AddARateSharedByAllItsRooms()
    {
        var roomType = new RoomType("Deluxe Room");
        var room104 = new Room("104", roomType);
        var room105 = new Room("105", roomType);

        var rate = roomType.AddRate("Standard", 79m);

        roomType.Rates.ShouldHaveSingleItem().ShouldBe(rate);
        rate.RoomType.ShouldBe(roomType);
        // the two rooms of the type are booked with the same rate
        room104.RoomType.Rates.ShouldContain(rate);
        room105.RoomType.Rates.ShouldContain(rate);
    }

    [Fact]
    public void AddARateWithConditions()
    {
        var roomType = new RoomType("Deluxe Room");

        var rate = roomType.AddRate("Non-refundable", 79m, "No refund after booking");

        rate.Description.ShouldBe("No refund after booking");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void NotAddARateWithAnInvalidPrice(decimal pricePerNight)
    {
        var roomType = new RoomType("Deluxe Room");

        Action act = () => roomType.AddRate("Standard", pricePerNight);

        act.ShouldThrow<ArgumentException>();
        roomType.Rates.ShouldBeEmpty();
    }

    [Fact]
    public void BeOpenForSaleWhenCreated()
    {
        var roomType = new RoomType("Deluxe Room");

        roomType.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void CloseAndOpenAgainForSale()
    {
        var roomType = new RoomType("Deluxe Room");

        roomType.Deactivate();
        roomType.IsActive.ShouldBeFalse();

        roomType.Activate();
        roomType.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void KeepTheBedsWhenTheTextsOfALanguageAreCleared()
    {
        var roomType = new RoomType("Deluxe Room");
        roomType.SetBedConfiguration("nl", "Kingsize bed");
        roomType.SetTexts("nl", "Deluxe kamer", null, null, null);

        roomType.SetTexts("nl", " ", null, null, null);

        var translation = roomType.Translations.ShouldHaveSingleItem();
        translation.Name.ShouldBeNull();
        translation.BedConfiguration.ShouldBe("Kingsize bed");
    }

    [Fact]
    public void RemoveTheLanguageWhenNoTextIsLeft()
    {
        var roomType = new RoomType("Deluxe Room");
        roomType.SetTexts("nl", "Deluxe kamer", null, null, null);

        roomType.SetTexts("nl", null, null, null, null);

        roomType.Translations.ShouldBeEmpty();
    }

    [Fact]
    public void GiveTheNameInTheAskedLanguageOrTheEnglishOne()
    {
        var roomType = new RoomType("Deluxe Room");
        roomType.SetTexts("nl", "  Deluxe kamer  ", null, null, null);

        roomType.NameIn("nl").ShouldBe("Deluxe kamer");
        roomType.NameIn("fr").ShouldBe("Deluxe Room");
    }
}
