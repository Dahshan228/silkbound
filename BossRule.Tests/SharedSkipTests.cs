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
        skip.Received("A", 1, 0);
        Assert.False(skip.TakeDue("A", inCutscene: true, skippable: false, now: 3));
        Assert.True(skip.TakeDue("A", inCutscene: true, skippable: true, now: 9.5));
    }

    // an old skip must not skip a later cutscene in the same room
    [Fact]
    public void A_held_skip_is_dropped_after_10_s() {
        var skip = new SharedSkip();
        skip.Received("A", 1, 0);
        Assert.False(skip.TakeDue("A", inCutscene: true, skippable: true, now: 10.5));
    }

    [Fact]
    public void A_skip_is_used_once() {
        var skip = new SharedSkip();
        skip.Received("A", 1, 0);
        Assert.True(skip.TakeDue("A", inCutscene: true, skippable: true, now: 1));
        Assert.False(skip.TakeDue("A", inCutscene: true, skippable: true, now: 2));
    }

    // a cutscene of several parts (the opening: one skip skips one part): both pressing for the same part skip it once,
    // never the part after (each game's own press, then the other's, skipped two parts)
    [Fact]
    public void Both_pressing_for_the_same_part_skips_it_once() {
        var skip = new SharedSkip();
        Assert.Equal(1, skip.OwnSkip("A"));
        skip.Received("A", 1, 0);
        Assert.False(skip.TakeDue("A", inCutscene: true, skippable: true, now: 1));
    }

    // a game behind by two skips catches up, one part at a time
    [Fact]
    public void A_game_behind_catches_up_one_skip_at_a_time() {
        var skip = new SharedSkip();
        skip.Received("A", 2, 0);
        Assert.True(skip.TakeDue("A", inCutscene: true, skippable: true, now: 1));
        Assert.True(skip.TakeDue("A", inCutscene: true, skippable: true, now: 2));
        Assert.False(skip.TakeDue("A", inCutscene: true, skippable: true, now: 3));
    }

    // each applied skip opens a new hold for the next: the next part's skip charge (about 8 s in the opening) fits
    [Fact]
    public void Catching_up_holds_from_each_applied_skip() {
        var skip = new SharedSkip();
        skip.Received("A", 2, 0);
        Assert.True(skip.TakeDue("A", inCutscene: true, skippable: true, now: 3));
        Assert.True(skip.TakeDue("A", inCutscene: true, skippable: true, now: 12));
    }

    // the count starts again in each room's cutscene (the game checks each frame, so it is in B before B's skips come)
    [Fact]
    public void Skips_are_counted_per_room() {
        var skip = new SharedSkip();
        skip.OwnSkip("A");
        Assert.False(skip.TakeDue("B", inCutscene: true, skippable: true, now: 0));
        skip.Received("B", 1, 0);
        Assert.True(skip.TakeDue("B", inCutscene: true, skippable: true, now: 1));
    }

    // a skip from a cutscene in another room leaves this room's count alone (three players, two cutscenes)
    [Fact]
    public void Another_rooms_skips_do_not_touch_this_rooms_count() {
        var skip = new SharedSkip();
        skip.OwnSkip("A");
        skip.Received("B", 5, 0);
        skip.Received("A", 1, 0);
        Assert.False(skip.TakeDue("A", inCutscene: true, skippable: true, now: 1));
    }
}
