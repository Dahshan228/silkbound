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

    /// <summary>
    /// After a pose went out, the hero's own clip goes again once she shows: a tool's end shows her without starting a
    /// clip, so the others kept her in its last pose (Linecaster Catch Small) until her next one.
    /// </summary>
    public sealed class End {
        /// <summary>Whether a pose went out since the hero last showed.</summary>
        public bool Pending { get; private set; }

        /// <summary>A pose clip went out.</summary>
        public void Sent() => Pending = true;

        /// <summary>Whether the hero's clip is to go again now (once per pose).</summary>
        public bool Due(bool heroShown) {
            if (!Pending || !heroShown) return false;
            Pending = false;
            return true;
        }
    }
}
