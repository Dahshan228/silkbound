using BossRule;
using Xunit;

namespace BossRule.Tests;

// (Silkbound 0.3.24) the shared cocoon as this game sees it change: its own death or break, or another game's
public class CocoonWatchTests {
    [Fact]
    public void The_first_look_is_not_a_change() =>
        Assert.Equal(CocoonWatch.Change.First, new CocoonWatch().Next("Bone_05|g1"));

    [Fact]
    public void This_games_death_that_moved_the_cocoon_is_its_own() {
        var watch = new CocoonWatch();
        watch.Next("|");
        watch.OwnStep(before: "|", after: "Bone_05|g1");
        Assert.Equal(CocoonWatch.Change.Own, watch.Next("Bone_05|g1"));
    }

    // (final review #6) both died at the boss room's one corpse marker: this game's death left the cocoon where it was,
    // and the other player's break afterwards is theirs (this player's silk comes back, the cocoon here goes)
    [Fact]
    public void A_death_that_left_the_cocoon_where_it_was_does_not_hide_the_next_break() {
        var watch = new CocoonWatch();
        watch.Next("Bone_05|g1");
        watch.OwnStep(before: "Bone_05|g1", after: "Bone_05|g1");
        Assert.Equal(CocoonWatch.Change.Remote, watch.Next("|"));
    }

    [Fact]
    public void Another_games_death_is_remote() {
        var watch = new CocoonWatch();
        watch.Next("|");
        Assert.Equal(CocoonWatch.Change.Remote, watch.Next("Bone_05|g1"));
    }
}
