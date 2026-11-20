using Rise.Shared.Common;
using Shouldly;

namespace Rise.Client.Common;

/// <summary>
/// tests for <see cref="Combinatorics"/>, the search uses it to try every group of free rooms for a party
/// </summary>
public class CombinatoricsShould
{
    private static readonly string[] Rooms = ["101", "102", "103", "104"];

    /// <summary>
    /// 4 rooms taken 2 by 2 give 6 groups, each group once and no room twice in a group
    /// </summary>
    [Fact]
    public void GiveEveryGroupOnce()
    {
        var groups = Combinatorics.GetCombinations(Rooms, 2);

        groups.Select(group => string.Join("+", group)).ShouldBe(
            ["101+102", "101+103", "101+104", "102+103", "102+104", "103+104"]);
    }

    /// <summary>
    /// the nb of groups follows the maths rule n choose k, eg 4 choose 3 is 4
    /// </summary>
    [Theory]
    [InlineData(1, 4)]
    [InlineData(3, 4)]
    [InlineData(4, 1)]
    public void GiveAsManyGroupsAsTheMathsRule(int roomsPerGroup, int expected)
    {
        Combinatorics.GetCombinations(Rooms, roomsPerGroup).Count.ShouldBe(expected);
    }

    /// <summary>
    /// asking for 0 rooms gives a single empty group, that is the stop case of the recursion
    /// </summary>
    [Fact]
    public void GiveOneEmptyGroupForZeroRooms()
    {
        var groups = Combinatorics.GetCombinations(Rooms, 0);

        groups.Count.ShouldBe(1);
        groups[0].ShouldBeEmpty();
    }

    /// <summary>
    /// ! more rooms than exist, or a negative nb, gives no group instead of a crash
    /// </summary>
    [Theory]
    [InlineData(5)]
    [InlineData(-1)]
    public void GiveNoGroupForAnImpossibleSize(int roomsPerGroup)
    {
        Combinatorics.GetCombinations(Rooms, roomsPerGroup).ShouldBeEmpty();
    }

    /// <summary>
    /// no free room at all gives no group of 1
    /// </summary>
    [Fact]
    public void GiveNoGroupWithoutRooms()
    {
        Combinatorics.GetCombinations(Array.Empty<string>(), 1).ShouldBeEmpty();
    }
}
