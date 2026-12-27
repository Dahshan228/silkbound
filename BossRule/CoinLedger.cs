using System;
using System.Collections.Generic;

namespace BossRule;

/// <summary>
/// (Silkbound 0.3.24, shared economy) This game's numbered coins and the ones taken. Every game flings the same coins
/// (<c>CoinPlan</c>: a fling's source seeds the random), numbered in spawn order; whoever takes one first pays the shared
/// wallet, and the other games remove it. A kill's source ("kill:&lt;id&gt;/…") is never used again; an object's
/// ("&lt;room&gt;:&lt;path&gt;#&lt;count&gt;/…") counts from the start on each visit, so its takes last one visit.
/// Unity-free.
/// </summary>
internal sealed class CoinLedger<T> where T : class {
    private readonly Dictionary<string, T> _live = new();
    private readonly Dictionary<T, (string Source, int Number)> _of = new();
    // ponytail: kill takes are kept for the session (a few bytes each); trim by age if sessions ever run for days
    private readonly HashSet<string> _taken = new();

    private static string Key(string source, int number) => source + "|" + number;

    private static bool IsKill(string source) => source.StartsWith("kill:");

    /// <summary>A numbered coin spawned here; false when it was taken elsewhere already (remove it at once).</summary>
    public bool Spawned(string room, string source, int number, T coin) {
        Forget(coin); // a pooled coin flung again
        var key = Key(source, number);
        if (_taken.Contains(key)) return false;
        _live[key] = coin;
        _of[coin] = (source, number);
        return true;
    }

    /// <summary>A shared coin's source and number; null for a coin not shared (or gone).</summary>
    public (string Source, int Number)? Of(T coin) => _of.TryGetValue(coin, out var of) ? of : null;

    /// <summary>The coin went away (back to its pool): a later take of what it was leaves it alone.</summary>
    public void Forget(T coin) {
        if (_of.TryGetValue(coin, out var of)) _live.Remove(Key(of.Source, of.Number));
        _of.Remove(coin);
    }

    /// <summary>This game's player touched the coin: true once (this game pays).</summary>
    public bool TakeLocal(string room, string source, int number) {
        var key = Key(source, number);
        if (!_taken.Add(key)) return false;
        if (_live.TryGetValue(key, out var coin)) Forget(coin);
        return true;
    }

    /// <summary>Another game took the coin: the coin to remove here (no pay), once.</summary>
    public T? TakeRemote(string packetRoom, string myRoom, string source, int number) {
        if (packetRoom != myRoom && !IsKill(source)) return null; // that object's fling is not this visit's
        var key = Key(source, number);
        _taken.Add(key);
        if (!_live.TryGetValue(key, out var coin)) return null;
        Forget(coin);
        return coin;
    }

    /// <summary>A room change: the coins are gone, objects' flings count again; kills' takes stay.</summary>
    public void Clear() {
        _live.Clear();
        _of.Clear();
        _taken.RemoveWhere(k => !IsKill(k));
    }
}

/// <summary>
/// (Silkbound 0.3.24) The server's word on a coin two players took at once: the first take keeps it, a later one within
/// <see cref="KeepSeconds"/> is refused (its game takes the money back). Unity-free.
/// </summary>
internal sealed class CoinClaims {
    /// <summary>Two takes of one coin race within a round trip; after that the other game has removed it.</summary>
    public const double KeepSeconds = 10;

    private readonly Dictionary<string, double> _at = new();

    public bool First(string key, double now) {
        if (_at.TryGetValue(key, out var at) && now - at <= KeepSeconds) return false;
        if (_at.Count > 512) Forget(now);
        _at[key] = now;
        return true;
    }

    private void Forget(double now) {
        var old = new List<string>();
        foreach (var pair in _at)
            if (now - pair.Value > KeepSeconds) old.Add(pair.Key);
        foreach (var key in old) _at.Remove(key);
    }
}

/// <summary>
/// (Silkbound 0.3.24, final review #1, #2) Which money flings are shared. Only a synced enemy's kill: every game runs its
/// death from the scene host's word and seeds the fling from the kill's id, so its coins match. A room object's fling
/// (a rosary deposit, a cache, a pot, the hero's thief-charm loss) comes out in the game whose own player hit it, unshared,
/// and pays once there; another player's hit (the copy of their swing, SSMP's replayed rosary hit) flings nothing here.
/// Numbered per visit, those drifted between games (a player entering late paid later hits twice) and each player's own
/// thief-charm coins shared one key. Unity-free.
/// </summary>
internal static class CoinRule {
    /// <summary>Mirrored (0.3.27): this game's player broke it; flung here, numbered, and sent so every game shows them.</summary>
    public enum Fling { Shared, Own, None, Mirrored }

    /// <param name="kill">The kill's source during HealthManager.SpawnCurrency, "" for an unsynced enemy, null otherwise.</param>
    /// <param name="foreignHit">Whether another player's hit is running here (their game flings these coins).</param>
    /// <param name="localHit">Whether this game's own player's hit is running here.</param>
    /// <param name="worldBreak">(0.3.50) Whether the world (a falling rock, an enemy) strikes a thing that breaks once: every
    /// game breaks it by itself, so its coins are the same ones in all. Each game's were its own, and paid once in each.</param>
    public static Fling Of(string? kill, bool foreignHit, bool localHit = false, bool worldBreak = false) =>
        !string.IsNullOrEmpty(kill) ? Fling.Shared
        : kill != null ? Fling.Own
        : foreignHit ? Fling.None
        : localHit ? Fling.Mirrored
        : worldBreak ? Fling.Shared : Fling.Own;

    /// <summary>The source of a thing the world breaks: its name and place, the same in every game of the room.</summary>
    public static string BreakSource(string name, float x, float y) =>
        FormattableString.Invariant($"break:{name}@{x:0.0},{y:0.0}");
}
