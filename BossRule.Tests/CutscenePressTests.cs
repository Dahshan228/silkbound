using Xunit;

namespace BossRule.Tests;

public class CutscenePressTests {
    // (user, 2026-11-26) "when one does the final binding of a boss it also triggers for the other"
    [Fact]
    public void A_step_comes_back_from_its_packet_state() {
        Assert.Equal(("Ready 2", "Bind 2"), CutscenePress.Decode(CutscenePress.Encode("Ready 2", "Bind 2")));
        Assert.Null(CutscenePress.Decode("Bind 2"));
        Assert.Null(CutscenePress.Decode("Ready 2\n"));
    }

    [Fact]
    public void Only_a_press_event_is_shared() {
        // Bind Or Needolin: ListenForCast wasPressed BIND, ListenForDreamNail wasPressed NEEDOLIN
        Assert.True(CutscenePress.IsPress("BIND", new[] { "BIND", "NEEDOLIN" }));
        // Needolin Strum's CANCEL is its isNotPressed: not collected as a press, so a player who lets go ends only theirs
        Assert.False(CutscenePress.IsPress("CANCEL", new[] { "BIND" }));
        Assert.False(CutscenePress.IsPress(null, new[] { "BIND" }));
    }

    [Fact]
    public void A_game_takes_the_step_only_from_the_same_state() {
        Assert.True(CutscenePress.Moves(("Ready 2", "Bind 2"), "Ready 2"));
        // it pressed too, or already went on: nothing moves back
        Assert.False(CutscenePress.Moves(("Ready 2", "Bind 2"), "Bind 2"));
        Assert.False(CutscenePress.Moves(("Ready 2", "Bind 2"), "Bind Burst 2"));
    }
}
