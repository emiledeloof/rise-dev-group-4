using Rise.Domain.Rooms;

namespace Rise.Domain.Tests.Rooms;

public class RoomShould
{
    [Fact]
    public void BeCreated()
    {
        var roomType = new RoomType("Standard");
        var room = new Room("101", roomType);

        room.RoomNumber.ShouldBe("101");
        room.RoomType.ShouldBe(roomType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("")]
    public void NotBeCreatedWithAnInvalidRoomNumber(string? roomNumber)
    {
        Action act = () => new Room(roomNumber!, new RoomType("Standard"));

        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void NotBeCreatedWithoutARoomType()
    {
        Action act = () => new Room("101", null!);

        act.ShouldThrow<ArgumentNullException>();
    }
}
