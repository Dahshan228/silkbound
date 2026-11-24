namespace BossRule;

/// <summary>
/// (Silkbound 0.3.24) The shared cocoon's changes as this game sees them, by its key ("scene|marker"): the first look,
/// this game's own death or break, or another game's. A change is this game's own only when its death or break moved
/// the cocoon to that key (final review #6: a death at the corpse marker the cocoon already lay at moved nothing, and the
/// flag it left took the other player's break afterwards for this game's own). Unity-free.
/// </summary>
internal sealed class CocoonWatch {
    public enum Change { None, First, Own, Remote }

    private string? _seen;
    private string? _ownKey;

    /// <summary>A step of this game's death or break: the key before and after it.</summary>
    public void OwnStep(string before, string after) {
        if (before != after) _ownKey = after;
    }

    /// <summary>The key this frame: what changed since the last.</summary>
    public Change Next(string key) {
        if (key == _seen) return Change.None;
        var first = _seen == null;
        _seen = key;
        if (first) {
            _ownKey = null;
            return Change.First;
        }
        if (key == _ownKey) {
            _ownKey = null;
            return Change.Own;
        }
        return Change.Remote;
    }

    /// <summary>Not connected with a shared wallet: the next look is a first one.</summary>
    public void Reset() {
        _seen = null;
        _ownKey = null;
    }
}
