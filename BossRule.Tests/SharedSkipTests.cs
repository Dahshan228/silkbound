using Xunit;

namespace BossRule.Tests;

public class SharedSkipTests {
    [Fact]
    public void Same_room_in_a_cutscene_applies() =>
        Assert.True(SharedSkip.Applies("Opening_Sequence", "Opening_Sequence", inCutscene: true));

    // the cleanest rule the user left to Claude: a cutscene is shared only when both are in it
    [Fact]
    public void Another_rooms_skip_is_ignored() =>
        Assert.False(SharedSkip.Applies("Tut_01", "Opening_Sequence", inCutscene: true));

    [Fact]
    public void Not_in_a_cutscene_is_ignored() =>
        Assert.False(SharedSkip.Applies("Opening_Sequence", "Opening_Sequence", inCutscene: false));

    // the friend's PC still loads the cinematic when the skip comes: it skips once it can
    [Fact]
    public void A_held_skip_applies_once_skippable_within_10_s() {
        var skip = new SharedSkip();
        skip.Received("A", 0);
        Assert.False(skip.TakeDue("A", inCutscene: true, skippable: false, now: 3));
        Assert.True(skip.TakeDue("A", inCutscene: true, skippable: true, now: 9.5));
    }

    // an old skip must not skip a later cutscene in the same room
    [Fact]
    public void A_held_skip_is_dropped_after_10_s() {
        var skip = new SharedSkip();
        skip.Received("A", 0);
        Assert.False(skip.TakeDue("A", inCutscene: true, skippable: true, now: 10.5));
    }

    // both pressed: each game skips once, never the cutscene after
    [Fact]
    public void A_skip_is_used_once() {
        var skip = new SharedSkip();
        skip.Received("A", 0);
        Assert.True(skip.TakeDue("A", inCutscene: true, skippable: true, now: 1));
        Assert.False(skip.TakeDue("A", inCutscene: true, skippable: true, now: 2));
    }
}
