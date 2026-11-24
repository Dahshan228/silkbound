namespace BossRule;

/// <summary>
/// (coop, 0.3.23.3) A cutscene skip shared by the players in it. Skips are counted per room's cutscene: a skip message
/// carries how many skips its sender has made there (a cutscene of several parts, as the opening, skips one part per
/// skip), and a game applies another's skip only while it has made fewer, so both pressing for the same part skip it
/// once, and a game behind catches up one part at a time. A skip applies here when this game is in the same room and
/// in its cutscene (shared only when both are in it), as soon as its cutscene is skippable, within
/// <see cref="HoldSeconds"/> of the last skip's arrival. Unity-free.
/// </summary>
internal sealed class SharedSkip {
    /// <summary>How long a received skip waits for this game's cutscene to become skippable (a slower load).</summary>
    public const double HoldSeconds = 10;

    /// <summary>The room the counts are for; they start again in another.</summary>
    private string? _room;

    /// <summary>This game's skips in that room's cutscene, its own and the ones it applied.</summary>
    private int _made;

    /// <summary>The most skips another game made there, from its last message, and when that came.</summary>
    private int _wanted;
    private double _at;

    /// <summary>Whether another game's skip from that room is this game's to apply.</summary>
    public static bool Applies(string myScene, string sentScene, bool inCutscene) => inCutscene && myScene == sentScene;

    /// <summary>This player skipped in that room: the count to send with it.</summary>
    public int OwnSkip(string scene) {
        Track(scene);
        return ++_made;
    }

    /// <summary>Another game made its count-th skip in that room, arriving now.</summary>
    public void Received(string scene, int count, double now) {
        // another room's cutscene is not this game's (TakeDue follows this game's room each frame)
        if (_room != null && scene != _room) return;
        Track(scene);
        if (count > _wanted) _wanted = count;
        _at = now;
    }

    /// <summary>
    /// Whether this game skips now: another game made more skips in this room than this game, this game is there and in
    /// its cutscene, the cutscene is skippable, and the last skip came within <see cref="HoldSeconds"/>. Each true counts
    /// as one skip made; past the hold the rest is dropped.
    /// </summary>
    public bool TakeDue(string myScene, bool inCutscene, bool skippable, double now) {
        Track(myScene);
        if (_made >= _wanted) return false;
        if (now - _at > HoldSeconds) {
            _wanted = _made;
            return false;
        }

        if (!skippable || !inCutscene) return false;
        _made++;
        // the next skip waits from here: the next part's skip charge comes after this one's fade
        _at = now;
        return true;
    }

    private void Track(string scene) {
        if (scene == _room) return;
        _room = scene;
        _made = 0;
        _wanted = 0;
    }
}
