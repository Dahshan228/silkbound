using System;
using System.Reflection;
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

    /// <summary>
    /// InputHandler.skippingCutscene, through reflection: a plugin reading that field directly made the host's hosting hang
    /// (CoopProbe's skip, 2026-11-23: hosting froze every time with it, never with it read through reflection).
    /// </summary>
    private static readonly FieldInfo? Skipping = typeof(InputHandler).GetField("skippingCutscene");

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
        // as the game's own input (InputHandler.CutsceneInput): not while a skip runs, its prompt still up during the
        // skip's fade; a skip applied then skipped the part after too
        var skipping = Skipping != null && (bool) Skipping.GetValue(input);
        var skippable = !skipping && input.SkipMode is SkipPromptMode.SKIP_PROMPT or SkipPromptMode.SKIP_INSTANT;
        if (!Pending.TakeDue(SceneManager.GetActiveScene().name, gm.GameState == GameState.CUTSCENE, skippable,
                UnityEngine.Time.unscaledTimeAsDouble)) {
            return;
        }

        _applyingReceived = true;
        Skipping?.SetValue(input, true);   // as CutsceneInput sets it; the skip's end (SkipCutsceneNoMash) clears it
        try {
            gm.SkipCutscene();
        } finally {
            _applyingReceived = false;
        }
    }
}
