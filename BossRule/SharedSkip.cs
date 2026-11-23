namespace BossRule;

/// <summary>
/// (coop, 0.3.23.3) A cutscene skip shared by the players in it: a skip another game sent applies here when this game
/// is in the same room and in its cutscene (shared only when both are in it), as soon as its cutscene is skippable,
/// within <see cref="HoldSeconds"/> of the skip's arrival, and once. One pending skip at a time: a newer one replaces
/// it. Unity-free.
/// </summary>
internal sealed class SharedSkip {
    /// <summary>How long a received skip waits for this game's cutscene to become skippable (a slower load).</summary>
    public const double HoldSeconds = 10;

    private string? _scene;
    private double _at;

    /// <summary>Whether another game's skip from that room is this game's to apply.</summary>
    public static bool Applies(string myScene, string sentScene, bool inCutscene) => inCutscene && myScene == sentScene;

    /// <summary>A skip from another game, in that room, arrived now.</summary>
    public void Received(string scene, double now) {
        _scene = scene;
        _at = now;
    }

    /// <summary>
    /// Whether this game skips now: the pending skip applies (<see cref="Applies"/>) and the cutscene is skippable,
    /// within <see cref="HoldSeconds"/> of the skip's arrival. True once; a skip past its hold is dropped.
    /// </summary>
    public bool TakeDue(string myScene, bool inCutscene, bool skippable, double now) {
        if (_scene == null) return false;
        if (now - _at > HoldSeconds) {
            _scene = null;
            return false;
        }

        if (!skippable || !Applies(myScene, _scene, inCutscene)) return false;
        _scene = null;
        return true;
    }
}
