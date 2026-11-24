using System;
using GlobalEnums;
using UnityEngine.SceneManagement;

namespace BossRule;

/// <summary>
/// (coop, 0.3.23.3) Cutscene skips shared by the players in a cutscene: this player's own skip goes to the others
/// (<see cref="Send"/>, relayed to every other player), and another game's skip, for this room, skips this game's
/// cutscene as its own skip would (GameManager.SkipCutscene) once it is skippable (<see cref="SharedSkip"/>). A skip
/// that came from another game is never sent on, so none echoes back or skips the cutscene after.
/// </summary>
internal static class SharedSkips {
    /// <summary>
    /// Sends this game's skip of a cutscene in that room, with its count of skips there (set by the client add-on).
    /// </summary>
    public static Action<string, int>? Send;

    private static readonly SharedSkip Pending = new();

    /// <summary>True while this game runs a skip another game sent: that one is not sent on.</summary>
    private static bool _applyingReceived;

    /// <summary>Harmony prefix on GameManager.SkipCutscene: this player's own skip of a cutscene goes to the others.</summary>
    // ReSharper disable once InconsistentNaming: Harmony binds it by name
    public static bool SkipPrefix(GameManager __instance) {
        if (!_applyingReceived && __instance.GameState == GameState.CUTSCENE) {
            var scene = SceneManager.GetActiveScene().name;
            Send?.Invoke(scene, Pending.OwnSkip(scene));
        }

        return true;
    }

    /// <summary>Another game's skip of a cutscene in that room.</summary>
    public static void Received(CutsceneSkip packet) =>
        Pending.Received(packet.Scene, packet.Count, UnityEngine.Time.unscaledTimeAsDouble);

    /// <summary>Each frame: a pending skip skips this game's cutscene in that room once it is skippable.</summary>
    public static void Tick() {
        var gm = GameManager.SilentInstance;
        var input = InputHandler.Instance;
        if (gm == null || input == null) return;
        var skippable = input.SkipMode is SkipPromptMode.SKIP_PROMPT or SkipPromptMode.SKIP_INSTANT;
        if (!Pending.TakeDue(SceneManager.GetActiveScene().name, gm.GameState == GameState.CUTSCENE, skippable,
                UnityEngine.Time.unscaledTimeAsDouble)) {
            return;
        }

        _applyingReceived = true;
        try {
            gm.SkipCutscene();
        } finally {
            _applyingReceived = false;
        }
    }
}
