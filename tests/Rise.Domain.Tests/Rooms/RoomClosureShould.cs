using Rise.Domain.Rooms;
using Shouldly;

namespace Rise.Domain.Tests.Rooms;

public class RoomClosureShould
{
    private readonly Room _room = new("101", "Deluxe Room", 2, new RoomType("Deluxe"));

    [Fact]
    public void AddClosure_SetsProperties()
    {
        var from = new DateOnly(2026, 6, 1);
        var to = new DateOnly(2026, 6, 10);
        var reason = "Painting and maintenance";

        var closure = _room.AddClosure(from, to, reason);

        closure.ShouldNotBeNull();
        closure.Room.ShouldBe(_room);
        closure.From.ShouldBe(from);
        closure.To.ShouldBe(to);
        closure.Reason.ShouldBe(reason);
        closure.IsActive.ShouldBeTrue();
        closure.IsDeleted.ShouldBeFalse();
        _room.Closures.ShouldContain(closure);
    }

    [Fact]
    public void AddClosure_ThrowsWhenToBeforeFrom()
    {
        var from = new DateOnly(2026, 6, 10);
        var to = new DateOnly(2026, 6, 5);

        var act = () => _room.AddClosure(from, to, "Invalid dates");

        act.ShouldThrow<ArgumentException>()
            .Message.ShouldContain("To must be >= From");
    }

    [Fact]
    public void AddClosure_AllowsSameDayFromAndTo()
    {
        var date = new DateOnly(2026, 6, 1);

        var closure = _room.AddClosure(date, date, "1 day closure");

        closure.From.ShouldBe(date);
        closure.To.ShouldBe(date);
    }
}
