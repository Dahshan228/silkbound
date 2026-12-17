using SSMP.Animation;
using Xunit;

namespace SSMP.Tests;

public class ToolPoseTests {
    [Fact]
    public void The_heros_own_clips_are_sent() => Assert.True(ToolPose.Sends(heroAnimator: true, toolAnimator: false, heroShown: true));

    // a tool FSM (the Linecaster) hides the hero's mesh and plays her pose on Tool Effects/Tool Hornet: the other
    // players saw her stand still through the whole cast
    [Fact]
    public void A_tool_pose_is_sent_while_the_hero_is_hidden() =>
        Assert.True(ToolPose.Sends(heroAnimator: false, toolAnimator: true, heroShown: false));

    // the tool sprite's leftover clips while the hero shows again would fight her own
    [Fact]
    public void A_tool_pose_is_not_sent_while_the_hero_shows() =>
        Assert.False(ToolPose.Sends(heroAnimator: false, toolAnimator: true, heroShown: true));

    [Fact]
    public void Another_animator_is_not_sent() => Assert.False(ToolPose.Sends(heroAnimator: false, toolAnimator: false, heroShown: false));

    // live (checks\fishing.ps1 PoseEnds): after the reel-in the hero showed again without starting a clip, so the
    // others kept her in Linecaster Catch Small
    [Fact]
    public void The_heros_clip_goes_again_once_she_shows_after_a_pose() {
        var end = new ToolPose.End();
        end.Sent();
        Assert.False(end.Due(heroShown: false));
        Assert.True(end.Due(heroShown: true));
    }

    [Fact]
    public void It_goes_again_once() {
        var end = new ToolPose.End();
        end.Sent();
        end.Due(heroShown: true);
        Assert.False(end.Due(heroShown: true));
    }

    [Fact]
    public void Without_a_pose_nothing_goes_again() => Assert.False(new ToolPose.End().Due(heroShown: true));
}
