using System;
using System.Reflection;
using System.Threading;
using GlobalEnums;
using MonoMod.RuntimeDetour;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Save;

/// <summary>(coop) The game's side of the save before a join.</summary>
internal sealed partial class OwnSave {
    /// <summary>What a player whose join is called off is told.</summary>
    internal const string Refusal =
        "Your game could not be saved, so you did not join. Quit to the menu and join from there.";

    /// <summary>The game's saves and restore points begun and not answered yet.</summary>
    private static int _writing;

    private static Hook? _saveHook, _restorePointHook;

    /// <summary>
    /// Whether a save is still being written. The game writes one in the background from its live values, so the host's
    /// values, put on meanwhile, would go into the player's own slot.
    /// </summary>
    internal static bool Writing => Volatile.Read(ref _writing) > 0;

    /// <summary>Count the game's saves from its start on.</summary>
    internal static void Register() {
        const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        _saveHook ??= new Hook(
            typeof(global::GameManager).GetMethod(nameof(global::GameManager.SaveGame), any, null,
                [typeof(int), typeof(Action<bool>), typeof(bool), typeof(AutoSaveName)], null)!,
            (Action<global::GameManager, int, Action<bool>, bool, AutoSaveName> orig, global::GameManager self,
                    int slot, Action<bool>? callback, bool withAutoSave, AutoSaveName name) =>
                orig(self, slot, Counted(callback), withAutoSave, name)
        );
        _restorePointHook ??= new Hook(
            typeof(global::GameManager).GetMethod(nameof(global::GameManager.CreateRestorePoint), any, null,
                [typeof(int), typeof(AutoSaveName), typeof(Action<bool>)], null)!,
            (Action<global::GameManager, int, AutoSaveName, Action<bool>> orig, global::GameManager self, int slot,
                AutoSaveName name, Action<bool>? callback) => orig(self, slot, name, Counted(callback))
        );
    }

    private static Action<bool> Counted(Action<bool>? callback) {
        Interlocked.Increment(ref _writing);
        return saved => {
            Interlocked.Decrement(ref _writing);
            callback?.Invoke(saved);
        };
    }

    /// <summary>Whether the player is in a save of their own (<see cref="Needed"/>).</summary>
    internal static bool InOwnGame(bool connected) {
        var gm = global::GameManager.SilentInstance;
        if (gm == null) return false;
        var inGame = gm.GameState is not (GameState.MAIN_MENU or GameState.INACTIVE);
        return Needed(inGame, gm.profileID, connected);
    }

    /// <summary>What the join does now, in the running game.</summary>
    internal Step Next() {
        var gm = global::GameManager.SilentInstance;
        return Next(
            Time.realtimeSinceStartupAsDouble, gm != null && gm.GameState == GameState.MAIN_MENU, Allowed(gm),
            GenericMessageCanvas.IsActive, Writing
        );
    }

    /// <summary>
    /// The game's own condition for the save of a quit at any moment (UIManager.EmergencyReturnToMainMenu), and not in a
    /// room change or in a cutscene's or the quit's own scene.
    /// </summary>
    private static bool Allowed(global::GameManager? gm) =>
        gm != null && HeroController.SilentInstance != null && gm.playerData is { } pd &&
        gm.GameState is GameState.PLAYING or GameState.PAUSED &&
        !pd.disablePause && !pd.disableSaveQuit && (InteractManager.BlockingInteractable == null || pd.atBench) &&
        gm.inputHandler.PauseAllowed && !ScenePreloader.HasPendingOperations && !gm.IsInSceneTransition &&
        !GenericMessageCanvas.IsActive && gm.IsGameplayScene();

    /// <summary>The game's own save, with what its quit does first (GameManager.ReturnToMainMenu).</summary>
    internal void Begin() {
        Logger.Info("(coop) A join taken while playing: the player's own game is saved first");
        try {
            var gm = global::GameManager.instance;
            gm.AwardQueuedAchievements();
            gm.TimePasses();
            gm.SaveGame(saved => {
                Logger.Info($"(coop) The save before the join: {(saved ? "written" : "failed")}");
                Answered(saved);
            });
        } catch (Exception e) {
            Logger.Error($"Could not save the player's own game before the join:\n{e}");
            Answered(false);
        }
    }
}
