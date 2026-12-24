using BossRule;
using Xunit;

namespace BossRule.Tests;

public class LavaClimbTests {
    private const ushort Me = LavaClimbRule.Self;

    [Fact]
    public void TheLavaIsAfterTheLowestStillClimbing() {
        var climb = new LavaClimbRule([0, 1]);
        (ushort, float)[] places = [(Me, 80f), (0, 50f), (1, 20f), (7, 1f)]; // 7 came in later: no climber
        Assert.Equal(20f, climb.Lowest(places));
        climb.Out(1);
        Assert.Equal(50f, climb.Lowest(places));
        climb.Out(0);
        climb.Out(Me);
        Assert.Null(climb.Lowest(places));
    }

    [Fact]
    public void EveryoneOutStartsAgainOnceAllAreDoneFalling() {
        var climb = new LavaClimbRule([0]);
        climb.Out(0);
        Assert.True(climb.IsOut(0));
        Assert.False(climb.FriendClimbs);
        Assert.False(climb.AllOut);
        climb.Out(Me);
        Assert.True(climb.AllOut);
        climb.Ready(0);
        Assert.False(climb.Restarts); // this game's hero is still falling
        climb.Ready(Me);
        Assert.True(climb.Restarts);
        climb.Restart();
        Assert.False(climb.AllOut);
        Assert.True(climb.FriendClimbs);
    }

    [Fact]
    public void OneWhoLeavesIsNoLongerWaitedFor() {
        var climb = new LavaClimbRule([0]);
        climb.Ready(Me);
        Assert.False(climb.Restarts);
        climb.Gone(0);
        Assert.True(climb.Restarts);
        Assert.False(climb.Shared);
    }

    [Fact]
    public void ALateComersFallIsNoClimbers() {
        var climb = new LavaClimbRule([0]);
        climb.Ready(7);
        Assert.False(climb.IsOut(7));
        Assert.Equal([(ushort) 0], climb.Others);
    }
}
