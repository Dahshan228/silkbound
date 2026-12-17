namespace SSMP.Animation;

/// <summary>
/// (Silkbound, remote fishing) Which of the local hero's animators the other players see: her own, and while a tool FSM
/// hides her mesh, the tool sprite that shows her pose instead (Tool Effects/Tool Hornet: the Linecaster's cast, charge,
/// fishing and reel; the other players saw her stand still through all of it). No Unity here: the tests compile it.
/// </summary>
internal static class ToolPose {
    /// <summary>Whether a clip started on this animator is sent to the other players.</summary>
    public static bool Sends(bool heroAnimator, bool toolAnimator, bool heroShown) =>
        heroAnimator || toolAnimator && !heroShown;
}
