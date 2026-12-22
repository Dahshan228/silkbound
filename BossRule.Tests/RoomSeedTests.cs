using Xunit;

namespace BossRule.Tests;

public class RoomSeedTests {
    /// <summary>The same everywhere, and another for another room or session.</summary>
    [Fact]
    public void SameInEveryGame() {
        Assert.Equal(RoomSeed.Of(7, "Dust_Maze_01"), RoomSeed.Of(7, "Dust_Maze_01"));
        Assert.NotEqual(RoomSeed.Of(7, "Dust_Maze_01"), RoomSeed.Of(7, "Dust_Maze_02"));
        Assert.NotEqual(RoomSeed.Of(7, "Dust_Maze_01"), RoomSeed.Of(8, "Dust_Maze_01"));
        Assert.True(RoomSeed.Of(-1, "x") >= 0);
    }
}
