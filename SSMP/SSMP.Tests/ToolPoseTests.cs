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
}
