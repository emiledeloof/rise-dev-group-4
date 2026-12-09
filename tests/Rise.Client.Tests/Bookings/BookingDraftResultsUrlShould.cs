using Shouldly;

namespace Rise.Client.Bookings;

/// <summary>
/// tests for <see cref="BookingDraft.ResultsUrl"/>, the link back to the rooms of the extras, guest and overview pages
/// </summary>
public class BookingDraftResultsUrlShould
{
    [Fact]
    public void KeepTheDatesGuestsAndNumberOfRoomsOfTheSearch()
    {
        // arrange, a group of 4 in 2 rooms
        var draft = new BookingDraft();
        draft.SetRooms(new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 12), 4, [TestDrafts.DoubleRoom, TestDrafts.DoubleRoom]);

        // act and assert, without rooms= the results page would fall back to 1 room
        draft.ResultsUrl.ShouldBe("/search/results?checkIn=2027-03-10&checkOut=2027-03-12&adults=4&rooms=2");
    }
}
