using Rise.Shared.Rooms;
using Shouldly;

namespace Rise.Client.Rooms;

/// <summary>
/// tests for the take rule of the room list request
/// plain c# tests, no rendering needed because the validator is not a component
/// </summary>
public class RoomListValidatorShould
{
    // one validator reused by every test, xunit creates a new instance of the class per test anyway
    private readonly RoomRequest.List.Validator _validator = new();

    /// <summary>
    /// 0 to 20 rooms is fine, 3 is what the landing page asks for, 0 only the totals for the search bar
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(20)]
    public void AcceptATakeBetweenZeroAndTwenty(int take)
    {
        _validator.Validate(new RoomRequest.List { Take = take }).IsValid.ShouldBeTrue();
    }

    /// <summary>
    /// a negative take or too many rooms is refused
    /// </summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(21)]
    public void RejectATakeOutsideZeroToTwenty(int take)
    {
        _validator.Validate(new RoomRequest.List { Take = take }).IsValid.ShouldBeFalse();
    }
}
