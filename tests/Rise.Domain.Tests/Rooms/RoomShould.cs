using Rise.Domain.Rooms;

namespace Rise.Domain.Tests.Rooms;

public class RoomShould
{
    [Fact]
    public void BeCreated()
    {
        var roomType = new RoomType("Standard");
        var room = new Room("101", "Single Room", roomType);

        room.RoomNumber.ShouldBe("101");
        room.Name.ShouldBe("Single Room");
        room.RoomType.ShouldBe(roomType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("")]
    public void NotBeCreatedWithAnInvalidRoomNumber(string? roomNumber)
    {
        Action act = () => new Room(roomNumber!, "Single Room", new RoomType("Standard"));

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void NotBeCreatedWithoutARoomType()
    {
        Action act = () => new Room("101", "Single Room", null!);

        act.ShouldThrow<ArgumentNullException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("")]
    public void NotBeCreatedWithAnInvalidName(string? name)
    {
        Action act = () => new Room("101", name!, new RoomType("Standard"));

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void AddARate()
    {
        var room = new Room("101", "Single Room", new RoomType("Standard"));

        var rate = room.AddRate("Standard", 79m);

        room.Rates.ShouldHaveSingleItem().ShouldBe(rate);
        rate.Room.ShouldBe(room);
        rate.PricePerNight.ShouldBe(79m);
    }

    /// <summary>
    /// the conditions given to AddRate are kept on the rate
    /// </summary>
    [Fact]
    public void AddARateWithConditions()
    {
        var room = new Room("101", "Single Room", new RoomType("Standard"));

        var rate = room.AddRate("Non-refundable", 79m, "No refund after booking");

        rate.Description.ShouldBe("No refund after booking");
    }

    /// <summary>
    /// conditions are optional, the existing calls without them still work
    /// </summary>
    [Fact]
    public void AddARateWithoutConditions()
    {
        var room = new Room("101", "Single Room", new RoomType("Standard"));

        var rate = room.AddRate("Standard", 79m);

        rate.Description.ShouldBeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void NotAddARateWithAnInvalidPrice(decimal pricePerNight)
    {
        var room = new Room("101", "Single Room", new RoomType("Standard"));

        Action act = () => room.AddRate("Standard", pricePerNight);

        act.ShouldThrow<ArgumentException>();
        room.Rates.ShouldBeEmpty();
    }
}
