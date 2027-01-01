using System.Collections.Generic;
using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class TakeoverStatesTests {
    // Coral_02's Pilgrim BellThrower at the takeover (probe_room_cycles, 2026-11-14): its Patrol's walk refused
    [Fact]
    public void Unitys_refused_coroutine_line_is_a_refusal() => Assert.True(TakeoverStates.RefusedCoroutine(
        "Coroutine 'DoCoroutine' couldn't be started because the the game object 'Pilgrim BellThrower' is inactive!"));

    [Fact]
    public void Another_error_is_not_a_refusal() => Assert.False(TakeoverStates.RefusedCoroutine(
        "NullReferenceException: Object reference not set to an instance of an object"));

    // a line that only names a coroutine is not Unity's refusal
    [Fact]
    public void A_coroutine_line_that_was_not_refused_is_not_a_refusal() => Assert.False(TakeoverStates.RefusedCoroutine(
        "Coroutine 'DoCoroutine' started"));

    // (Silkbound, 2026-11-24 play) Room_Forge's Dock Flyer, mid-attack when the host left: the takeover replayed its
    // Dormant (renderer off) and it flew on invisible in both games, still hitting
    [Theory]
    [InlineData("Dormant")]
    [InlineData("Opened")]
    public void A_takeover_replays_no_resting_state(string state) => Assert.False(TakeoverStates.ReplaysAtTakeover(state));

    [Theory]
    [InlineData("Init")]
    [InlineData("Initialise")]
    [InlineData("Init Pause")]
    [InlineData("Deparents")]
    public void A_takeover_still_replays_the_start_up(string state) => Assert.True(TakeoverStates.ReplaysAtTakeover(state));

    // (Silkbound, 2026-11-24 play: "a lot of other enemies too") a start-up that hides an enemy until it emerges hid one
    // already out when the host left
    [Theory]
    [InlineData("SetMeshRenderer")]
    [InlineData("SetSpriteRenderer")]
    [InlineData("Tk2dSpriteSetColor")]
    [InlineData("Tk2dSpriteTweenColor")]
    [InlineData("FadeNestedFadeGroup")]
    public void A_takeover_does_not_replay_how_the_enemy_looks(string action) =>
        Assert.False(TakeoverStates.ReplaysActionAtTakeover(action));

    [Theory]
    [InlineData("FindChild")]
    [InlineData("GetOwner")]
    [InlineData("SetGravity2dScale")]
    public void A_takeover_still_replays_the_set_up(string action) => Assert.True(TakeoverStates.ReplaysActionAtTakeover(action));

    // (0.3.51) Lace stood still in ComboSlash 3: her combo's clip was put at its end, past the frame that state waits for
    [Theory]
    [InlineData(true, false, true, "Entered")]
    [InlineData(true, true, false, "Entered")]
    [InlineData(false, false, true, "CopysFrame")]
    [InlineData(false, false, false, "CopysEnd")]
    [InlineData(false, true, true, "CopysEnd")]
    public void A_takeover_goes_on_in_the_clip_where_it_was(bool entered, bool loops, bool plays, string expected) =>
        Assert.Equal(expected, TakeoverStates.ClipFrom(entered, loops, plays).ToString());

    [Theory]
    [InlineData("Walk", "Start,Init")]       // the short way, not through Sleep
    [InlineData("Start", "")]
    [InlineData("Stunned", "Start,Init")]    // from anywhere: up to where there is more than one way
    public void A_takeover_knows_the_states_before(string current, string expected) {
        var ways = new Dictionary<string, string[]> {
            ["Start"] = ["Init"], ["Init"] = ["Sleep", "Walk"], ["Sleep"] = ["Walk"], ["Walk"] = ["Walk"], ["Stunned"] = ["Walk"]
        };
        var path = string.Join(",", TakeoverStates.PathTo("Start", current, state => ways[state]));
        Assert.Equal(expected, path);
    }

    [Theory]
    [InlineData("StartCrawler", true)]
    [InlineData("StopWalkerV2", false)]
    [InlineData("SetCrawlerSpeed", null)]
    public void A_takeover_knows_what_sets_an_enemy_going(string action, bool? going) => Assert.Equal(going, TakeoverStates.SetsGoing(action));

    // (0.3.55) the Trapper's Throw Anim End: shown falling (a clip with no end), it waited for the end of his throw's
    [Theory]
    [InlineData("Tk2dWatchAnimationEvents", true)]
    [InlineData("DecelerateXY,Tk2dWatchAnimationEventsV2", true)]
    [InlineData("Tk2dPlayAnimationWithEvents", false)]
    [InlineData("Tk2dPlayAnimation,Tk2dWatchAnimationEvents", false)]   // a clip of its own
    [InlineData("Wait", false)]
    public void A_takeover_knows_a_state_that_waits_on_an_earlier_clip(string steps, bool waits) =>
        Assert.Equal(waits, TakeoverStates.WaitsForEarlierClip(steps.Split(',')));
}
