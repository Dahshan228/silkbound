using SSMP.Game.Server;
using Xunit;

namespace SSMP.Tests;

public class RoomOccupancyTests {
    [Theory]
    [InlineData(false)]                      // nobody there
    [InlineData(false, true)]                // a wipe: the first one back
    [InlineData(false, true, true)]
    [InlineData(true, false)]                // a friend still fights (or is back already): their fight goes on
    [InlineData(true, true, false)]
    public void A_room_with_only_dead_players_is_not_played(bool played, params bool[] othersDead) =>
        Assert.Equal(played, RoomOccupancy.IsPlayed(othersDead));
}
