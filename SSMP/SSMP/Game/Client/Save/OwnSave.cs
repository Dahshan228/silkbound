namespace SSMP.Game.Client.Save;

/// <summary>
/// (coop) A friend who joins while playing a save of their own has it saved to its own slot first, as a quit to
/// the menu saves it: the slot stayed as last saved, and what they did since was lost. One of these is
/// made for a join and asked each frame what comes next. No save, no join: the player stays in their own game.
/// </summary>
internal sealed partial class OwnSave {
    /// <summary>How long a join waits for a moment the game allows a quit in (a cutscene, a room change, a death).</summary>
    internal const double MomentSeconds = 15;

    /// <summary>How long a join waits for the save once it has begun.</summary>
    internal const double SaveSeconds = 10;

    internal enum Step { Wait, Save, Join, Refuse }

    private readonly double _asked;
    private double? _begun;
    private bool? _saved;

    internal OwnSave(double now) => _asked = now;

    /// <summary>
    /// Whether the game holds a save of this player's own to write. After any join the slot is 0 until a save is loaded
    /// (SaveManager.SetSaveWithData), so the host's world, left by a drop or a kick, is never written.
    /// </summary>
    internal static bool Needed(bool inGame, int slot, bool connected) => inGame && slot > 0 && !connected;

    /// <summary>The game's answer to the save.</summary>
    internal void Answered(bool saved) => _saved = saved;

    /// <param name="now">The time in seconds.</param>
    /// <param name="atMenu">Whether the player has quit to the menu since, which saves by itself.</param>
    /// <param name="allowed">Whether the game would save at a quit now.</param>
    /// <param name="errorShown">Whether the game's own box for a failed save is open: it answers once that is closed.</param>
    /// <param name="writing">Whether another save is still being written.</param>
    internal Step Next(double now, bool atMenu, bool allowed, bool errorShown, bool writing = false) {
        if (_begun is not { } begun) {
            if (atMenu) return Step.Join;
            if (allowed) {
                _begun = now;
                return Step.Save;
            }

            return now - _asked >= MomentSeconds ? Step.Refuse : Step.Wait;
        }

        if (_saved == true && !writing) return Step.Join;
        return _saved == false || errorShown || now - begun >= SaveSeconds ? Step.Refuse : Step.Wait;
    }
}
