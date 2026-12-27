using System;
using System.Collections.Generic;
using GlobalSettings;
using HarmonyLib;
using SSMP.Game.Client.Economy;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BossRule;

/// <summary>
/// (Silkbound 0.3.24, shared economy) The same coins in every game, each taken once. A money fling
/// (FlingUtils.SpawnAndFling / SpawnAndFlingShellShards with a rosary or shard prefab) runs with Unity's random seeded
/// from its source, so every game that runs it flings the same coins the same way, numbered in spawn order into the
/// <see cref="CoinLedger{T}"/>. Only a synced enemy's kill is shared, sourced by the drop id its death came with (SSMP's
/// KillDrops); a room object's coins come out in the game whose own player hit it (<see cref="CoinRule"/>), and (0.3.27)
/// that game sends the fling (<see cref="CoinFling"/>) so the other games in the room fling the same coins. A touch pays the shared
/// wallet once here and sends the take; another game's take removes the coin here, unpaid; a take the server refused
/// (another game's came first) takes its money back. An unsynced enemy's coins stay this game's own, as before.
/// Only while connected with a shared wallet (full synchronisation).
/// </summary>
internal static class SharedCoins {
    /// <summary>Sends this game's take; null while not connected.</summary>
    public static Action<CoinTake>? Send;

    private static readonly CoinLedger<CurrencyObjectBase> Ledger = new();

    // each kill's flings so far (its base, extra shards and extra rosaries)
    private static readonly Dictionary<string, int> Flings = new();
    private static string? _room;

    // during HealthManager.SpawnCurrency: the kill's source, or "" for an unsynced enemy (this game's own coins)
    private static string? _kill;

    // another player's hits running here on a money object (their game flings its coins), and this game's player's
    // (flung here and sent: Mirrored): CoinRule
    private static int _foreign, _local;

    // (0.3.50) during the world's hit on a thing that breaks once: its source (CoinRule.BreakSource)
    private static string? _struck;

    /// <summary>(0.3.27) Sends a room object's fling to the other games; null while not connected.</summary>
    public static Action<CoinFling>? SendFling;

    // this game's mirrored flings: "fling:<game>/<n>", never the same as another game's
    private static readonly string Game = Guid.NewGuid().ToString("N").Substring(0, 8);
    private static int _sent;

    // during another game's fling replayed here: its source
    private static string? _mirror;

    private static GameObject?[] Prefabs() => [
        Gameplay.SmallGeoPrefab, Gameplay.MediumGeoPrefab, Gameplay.LargeGeoPrefab, Gameplay.LargeSmoothGeoPrefab,
        Gameplay.ShellShardPrefab, Gameplay.ShellShardMidPrefab
    ];

    // during a shared coin's collect: the wallet change it made
    private static bool _collecting;
    private static (int Amount, CurrencyType Type)? _paid;

    private static bool Shares() => Send != null && KillDrops.WalletShared;

    public static void Apply(Harmony harmony) {
        harmony.Patch(AccessTools.Method(typeof(HealthManager), "SpawnCurrency"),
            prefix: new HarmonyMethod(typeof(SharedCoins), nameof(SpawnCurrencyPrefix)),
            finalizer: new HarmonyMethod(typeof(SharedCoins), nameof(SpawnCurrencyFinalizer)));
        foreach (var fling in new[] { nameof(FlingUtils.SpawnAndFling), nameof(FlingUtils.SpawnAndFlingShellShards) }) {
            harmony.Patch(AccessTools.Method(typeof(FlingUtils), fling),
                prefix: new HarmonyMethod(typeof(SharedCoins), nameof(FlingPrefix)),
                postfix: new HarmonyMethod(typeof(SharedCoins), nameof(FlingPostfix)));
        }
        harmony.Patch(AccessTools.Method(typeof(CurrencyObjectBase), "Collect"),
            prefix: new HarmonyMethod(typeof(SharedCoins), nameof(CollectPrefix)),
            postfix: new HarmonyMethod(typeof(SharedCoins), nameof(CollectPostfix)));
        harmony.Patch(AccessTools.Method(typeof(CurrencyManager), nameof(CurrencyManager.ChangeCurrency)),
            prefix: new HarmonyMethod(typeof(SharedCoins), nameof(ChangePrefix)));
        harmony.Patch(AccessTools.Method(typeof(CurrencyObjectBase), "OnDisable"),
            postfix: new HarmonyMethod(typeof(SharedCoins), nameof(DisablePostfix)));
        harmony.Patch(AccessTools.PropertyGetter(typeof(ToolItem), nameof(ToolItem.IsEquipped)),
            prefix: new HarmonyMethod(typeof(SharedCoins), nameof(IsEquippedPrefix)));
        // the room's money objects: a hit from another player's swing copy (or SSMP's replay of their rosary hit, whose
        // source is the cache itself) is theirs, and their game flings its coins
        foreach (var type in new[] { typeof(Breakable), typeof(BreakableHolder), typeof(RosaryCache) }) {
            harmony.Patch(AccessTools.Method(type, "Hit", [typeof(HitInstance)]),
                prefix: new HarmonyMethod(typeof(SharedCoins), nameof(HitPrefix)),
                finalizer: new HarmonyMethod(typeof(SharedCoins), nameof(HitFinalizer)));
        }
    }

    // __state: 1 another player's hit, 2 this game's player's, 3 the world's (a hazard, an enemy) on a thing that breaks
    // once, 0 the world's on one struck several times (counted per visit those drifted: this game's own, as before)
    public static void HitPrefix(MonoBehaviour __instance, HitInstance damageInstance, out byte __state) {
        __state = !Shares() ? (byte) 0
            : SSMP.Util.RemoteAttackComponent.IsRemoteAttack(damageInstance.Source) || damageInstance.Source == __instance.gameObject ? (byte) 1
            : damageInstance.IsHeroDamage ? (byte) 2
            : __instance is Breakable && _struck == null ? (byte) 3 : (byte) 0;
        if (__state == 1) _foreign++;
        if (__state == 2) _local++;
        if (__state == 3) {
            var at = __instance.transform.position;
            _struck = CoinRule.BreakSource(__instance.name, at.x, at.y);
        }
    }

    public static Exception? HitFinalizer(byte __state, Exception? __exception) {
        if (__state == 1) _foreign--;
        if (__state == 2) _local--;
        if (__state == 3) _struck = null;
        return __exception;
    }

    /// <summary>The room, with the visit's coins and counts cleared on a change.</summary>
    private static string Room() {
        var room = GameManager.SilentInstance?.sceneName ?? "";
        if (room == _room) return room;
        _room = room;
        Ledger.Clear();
        Flings.Clear();
        return room;
    }

    private static int Next(string key) {
        Flings.TryGetValue(key, out var count);
        Flings[key] = count + 1;
        return count;
    }

    private static bool IsMoney(GameObject? prefab) =>
        prefab && prefab!.GetComponent<CurrencyObjectBase>() is GeoControl or ShellShard;

    public static void SpawnCurrencyPrefix(HealthManager __instance) {
        if (Shares()) _kill = KillDrops.TryGet(__instance, out var id) ? CoinPlan.KillSource(id) : "";
    }

    public static Exception? SpawnCurrencyFinalizer(Exception? __exception) {
        _kill = null;
        return __exception;
    }

    internal sealed class Fling {
        public List<GameObject> Coins = null!;
        public int Start;
        public string Room = "";
        public string Source = "";
        public Random.State Saved;
    }

    /// <summary>False skips the fling: another player's hit, whose game flings these coins.</summary>
    public static bool FlingPrefix(FlingUtils.Config config, Transform? spawnPoint, Vector3 positionOffset,
        ref List<GameObject>? addToList, object[] __args, System.Reflection.MethodBase __originalMethod, out Fling? __state) {
        __state = null;
        if (!Shares() || !IsMoney(config.Prefab)) return true;
        // first: a new room clears the counts Next numbers from (read after it, a room's first kill numbered its necklace
        // fling /0 again, two coins under one id)
        var room = Room();
        var source = _mirror;
        if (source == null) {
            var fling = CoinRule.Of(_kill, _foreign > 0, _local > 0, _struck != null);
            if (fling == CoinRule.Fling.None) return false;
            if (fling == CoinRule.Fling.Own) return true;
            if (fling == CoinRule.Fling.Mirrored) {
                var prefab = Array.IndexOf(Prefabs(), config.Prefab);
                if (prefab < 0) return true;  // a coin the other games could not make: this game's own, as before
                source = $"fling:{Game}/{_sent++}";
                var at = spawnPoint ? spawnPoint!.TransformPoint(positionOffset) : positionOffset;
                SendFling?.Invoke(new CoinFling {
                    Room = Room(), Source = source, Prefab = (byte) prefab,
                    Shards = __originalMethod.Name == nameof(FlingUtils.SpawnAndFlingShellShards),
                    SpeedMin = config.SpeedMin, SpeedMax = config.SpeedMax, AngleMin = config.AngleMin, AngleMax = config.AngleMax,
                    OriginX = config.OriginVariationX, OriginY = config.OriginVariationY, X = at.x, Y = at.y, Z = at.z,
                    BlackThread = __args.Length > 4 ? (float) __args[4] : -1f,
                    AmountMin = config.AmountMin, AmountMax = config.AmountMax
                });
            } else {
                var shared = string.IsNullOrEmpty(_kill) ? _struck! : _kill!;
                source = shared + "/" + Next(shared);
            }
        }
        try {
            addToList ??= [];
            __state = new Fling { Coins = addToList, Start = addToList.Count, Room = room, Source = source, Saved = Random.state };
            Random.InitState(CoinPlan.Seed(source));
        } catch (Exception e) {
            Debug.LogWarning($"[BossRule] A money fling is not shared: {e.GetBaseException().Message}");
        }
        return true;
    }

    public static void FlingPostfix(Fling? __state) {
        if (__state == null) return;
        Random.state = __state.Saved;
        for (var i = __state.Start; i < __state.Coins.Count; i++) {
            if (__state.Coins[i] is not { } coinObject || coinObject.GetComponent<CurrencyObjectBase>() is not { } coin) continue;
            if (!Ledger.Spawned(__state.Room, __state.Source, i - __state.Start, coin)) {
                coin.Disable(0f);  // another game took it before it came out here
            }
        }
    }

    public static bool CollectPrefix(CurrencyObjectBase __instance, ref bool __result,
        out (string Source, int Number)? __state) {
        __state = null;
        if (!Shares() || Ledger.Of(__instance) is not { } of) return true;
        if (!Ledger.TakeLocal(Room(), of.Source, of.Number)) {
            __instance.Disable(0f);  // taken in another game a moment ago
            __result = false;
            return false;
        }
        __state = of;
        _collecting = true;
        _paid = null;
        return true;
    }

    public static void CollectPostfix(bool __result, (string Source, int Number)? __state) {
        if (__state is not { } of) return;
        _collecting = false;
        if (!__result || _paid is not { } paid) return;
        Send?.Invoke(new CoinTake {
            Room = _room ?? "", Source = of.Source, Number = of.Number, Amount = paid.Amount, Type = (byte) paid.Type
        });
    }

    public static void ChangePrefix(int amount, CurrencyType type) {
        if (_collecting) _paid = (amount, type);
    }

    public static void DisablePostfix(CurrencyObjectBase __instance) => Ledger.Forget(__instance);

    /// <summary>During a synced kill the thief's charm and the bone necklace answer for the killer.</summary>
    public static bool IsEquippedPrefix(ToolItem __instance, ref bool __result) {
        if (KillDrops.Perks is not { } perks || !KillDrops.WalletShared) return true;
        var (thief, necklace) = CoinPlan.PerksOf(perks);
        if (__instance == Gameplay.ThiefCharmTool) __result = thief;
        else if (__instance == Gameplay.BoneNecklaceTool) __result = necklace;
        else return true;
        return false;
    }

    /// <summary>A take from the server: another game's (the coin goes here, unpaid) or this game's that came second.</summary>
    public static void Received(CoinTake take) {
        if (take.Refused) {
            CurrencyManager.TakeCurrency(take.Amount, (CurrencyType) take.Type);
            Debug.Log($"[BossRule] Another game took the coin {take.Source}#{take.Number} first: {take.Amount} taken back");
            return;
        }
        if (!Shares()) return;
        if (Ledger.TakeRemote(take.Room, Room(), take.Source, take.Number) is { } coin && coin) coin.Disable(0f);
    }

    /// <summary>(0.3.27) Another player broke a money object in this room: the same coins come out here.</summary>
    public static void ReceivedFling(CoinFling f) {
        if (!Shares() || f.Room != Room()) return;
        if (f.Prefab >= Prefabs().Length || Prefabs()[f.Prefab] is not { } prefab || !prefab) return;
        var config = new FlingUtils.Config {
            Prefab = prefab, SpeedMin = f.SpeedMin, SpeedMax = f.SpeedMax, AngleMin = f.AngleMin, AngleMax = f.AngleMax,
            OriginVariationX = f.OriginX, OriginVariationY = f.OriginY, AmountMin = f.AmountMin, AmountMax = f.AmountMax
        };
        var at = new Vector3(f.X, f.Y, f.Z);
        _mirror = f.Source;
        try {
            if (f.Shards) FlingUtils.SpawnAndFlingShellShards(config, null, at);
            else FlingUtils.SpawnAndFling(config, null, at, null, f.BlackThread);
        } catch (Exception e) {
            Debug.LogWarning($"[BossRule] Another player's coins did not come out here: {e.GetBaseException().Message}");
        } finally {
            _mirror = null;
        }
    }

    /// <summary>A lost connection: the coins left out are this game's.</summary>
    public static void Reset() {
        Ledger.Clear();
        Flings.Clear();
        _room = null;
    }
}
