using System;
using System.Linq;
using GlobalSettings;
using HarmonyLib;
using SSMP.Game.Client;
using SSMP.Game.Client.Economy;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRule;

/// <summary>
/// (Silkbound 0.3.24, shared economy) The group's cocoon. Its money, room and marker are shared values (SSMP), so every
/// game spawns it when it loads that room. A death keeps the money of a cocoon not yet broken (<see cref="CocoonRule"/>:
/// the game's own death sets the cocoon's money to the wallet). Another game's death or break shows here at once: the
/// cocoon this game shows goes, the new one comes out if this game is in its room, and a break gives a player who died
/// into it what breaking their own gives (9 silk, the spool mended: <see cref="CocoonRule.OwnRestore"/>). Each player breaks it with their own hits (remote hits stay off it,
/// PersonalCocoon), and SSMP's claim on the break (ClaimHooks) pays it once when two break it at once.
/// Only while connected with a shared wallet (full synchronisation).
/// </summary>
internal static class SharedCocoon {
    // whether this game is connected, from the last tick
    private static bool _connected;

    private static bool Shares() => _connected && KillDrops.WalletShared;

    // the cocoon's changes: this game's own death or break, or another game's
    private static readonly CocoonWatch Watch = new();
    private static bool _looked;

    // the values the key was made from: a change replaces them (new string, new array), so a frame that kept both makes
    // no key (no string a frame)
    private static string? _seenScene;
    private static byte[]? _seenGuid;

    // whether this player died into the cocoon since it was last broken (another player's break gives their silk back)
    private static bool _died;

    public static void Apply(Harmony harmony) {
        var die = AccessTools.Method(typeof(HeroController), "Die", [typeof(bool), typeof(bool)]);
        harmony.Patch(AccessTools.EnumeratorMoveNext(die),
            prefix: new HarmonyMethod(typeof(SharedCocoon), nameof(DieStepPrefix)),
            postfix: new HarmonyMethod(typeof(SharedCocoon), nameof(DieStepPostfix)));
        harmony.Patch(AccessTools.Method(typeof(HeroController), nameof(HeroController.CocoonBroken), [typeof(bool), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(SharedCocoon), nameof(BrokenPrefix)));
    }

    public static void DieStepPrefix(out (int Pool, int Wallet, string Key) __state) {
        var pd = PlayerData.instance;
        __state = (pd.HeroCorpseMoneyPool, pd.geo, Key(pd));
    }

    /// <summary>The step of the game's death that moved the wallet into the cocoon: the old cocoon's money is kept.</summary>
    public static void DieStepPostfix((int Pool, int Wallet, string Key) __state) {
        var pd = PlayerData.instance;
        var after = Key(pd);
        Watch.OwnStep(__state.Key, after);
        if (after != __state.Key) _died = true;  // this game's death moved the cocoon
        if (!Shares() || !CocoonRule.DeathRan(__state.Pool, pd.HeroCorpseMoneyPool, __state.Wallet, pd.geo)) return;
        try {
            var deadPurse = Gameplay.DeadPurseTool is { } purse && purse.IsEquipped;
            (pd.HeroCorpseMoneyPool, pd.geo) =
                CocoonRule.PoolAfterDeath(__state.Pool, __state.Wallet, deadPurse, Gameplay.DeadPurseHoldPercent);
            _died = true;
            Debug.Log($"[BossRule] Death: the cocoon holds {pd.HeroCorpseMoneyPool} ({__state.Pool} kept), wallet {pd.geo}");
        } catch (Exception e) {
            Debug.LogWarning($"[BossRule] The cocoon's money is the game's own: {e.GetBaseException().Message}");
        }
    }

    public static void BrokenPrefix() {
        if (PlayerData.instance is { } pd) Watch.OwnStep(Key(pd), "|");  // a break clears the cocoon (Key of none)
        _died = false;  // the game's own break gives this player their silk
    }

    private static string Key(PlayerData pd) =>
        (pd.HeroCorpseScene ?? "") + "|" + (pd.HeroCorpseMarkerGuid is { } guid ? Convert.ToBase64String(guid) : "");

    /// <summary>Once per frame: another game's death or break shows here.</summary>
    public static void Tick(bool connected) {
        _connected = connected;
        if (!Shares() || PlayerData.instance is not { } pd) {
            Watch.Reset();
            _looked = false;
            return;
        }
        if (_looked && ReferenceEquals(pd.HeroCorpseScene, _seenScene) && ReferenceEquals(pd.HeroCorpseMarkerGuid, _seenGuid)) {
            return;
        }
        _looked = true;
        _seenScene = pd.HeroCorpseScene;
        _seenGuid = pd.HeroCorpseMarkerGuid;
        if (Watch.Next(Key(pd)) != CocoonWatch.Change.Remote) return;

        try {
            foreach (var shown in Object.FindObjectsByType<HitResponse>(FindObjectsSortMode.None)
                         .Where(r => r && PersonalCocoon.Is(r.gameObject.name)).Select(r => r.gameObject).Distinct()) {
                Object.Destroy(shown);
            }
            if (string.IsNullOrEmpty(pd.HeroCorpseScene)) {
                // what breaking their own gives (HeroController.CocoonBroken), to a player who died into it
                var (silk, spool) = CocoonRule.OwnRestore(_died, pd.IsSilkSpoolBroken, pd.silkMax);
                _died = false;
                Debug.Log($"[BossRule] Another player broke the cocoon: silk back here {silk}, spool mended {spool}");
                if (spool) {
                    pd.IsSilkSpoolBroken = false;
                    EventRegister.SendEvent(EventRegisterEvents.SpoolUnbroken);
                }
                if (silk && HeroController.SilentInstance is { } hero) hero.AddSilk(9, heroEffect: true);
            } else if (GameManager.SilentInstance is { } gm && pd.HeroCorpseScene == gm.sceneName) {
                Spawn(pd);
            }
        } catch (Exception e) {
            Debug.LogWarning($"[BossRule] The shared cocoon did not follow here: {e.GetBaseException().Message}");
        }
    }

    /// <summary>The cocoon in this room, as CustomSceneManager spawns it when the room loads.</summary>
    private static void Spawn(PlayerData pd) {
        var scenes = Object.FindObjectsByType<CustomSceneManager>(FindObjectsSortMode.None);
        if (scenes.FirstOrDefault(s => s.gameObject.scene.name == pd.HeroCorpseScene) is not { } sm || !sm.heroCorpsePrefab) return;
        Vector2 at = pd.HeroDeathScenePos;
        var marker = pd.HeroCorpseMarkerGuid != null ? HeroCorpseMarker.GetByGuid(pd.HeroCorpseMarkerGuid) : null;
        if (marker) at = marker.Position;
        var prefab = sm.heroCorpsePrefab;
        var cocoon = Object.Instantiate(prefab, new Vector3(at.x, at.y, prefab.transform.position.z), Quaternion.identity);
        if (marker && cocoon.GetComponent<RepositionFromWalls>() is { } reposition) {
            reposition.enabled = false;
            cocoon.transform.position = at;
        }
        cocoon.transform.SetParent(sm.transform, worldPositionStays: true);
        cocoon.transform.SetParent(null);
        Debug.Log($"[BossRule] Another player's death: the cocoon is here, {pd.HeroCorpseMoneyPool} in it");
    }
}
