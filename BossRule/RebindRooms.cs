using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace BossRule;

/// <summary>
/// (Silkbound) What a Rebind message says. From a game: Down (this player went down), Begun / Done / Failed (this
/// player's Bind at a downed friend's cocoon started, freed them with its heal, or freed no one), Expired (this
/// player's window ran out), Risen (this player is up again without a rescue: a boss won). From the server, as news
/// for a room: Down, Freed (with the heal; 0 for Risen), Ended (the down is a death after all); to a rescuer
/// alone, Failed (their Bind's Done found no one to free: the heal is theirs again).
/// </summary>
internal enum RebindKind : byte { Down, Begun, Done, Failed, Expired, Risen, Freed, Ended }

/// <summary>(Silkbound) One piece of the server's Rebind news for a room's players (Passed: a Down's seconds gone
/// already, for a player who comes in after it).</summary>
internal sealed record RebindNews(RebindKind Kind, ushort Player, string Scene, byte Heal, byte Passed = 0);

/// <summary>
/// (Silkbound) Downed players as the server sees them: in which room, whether a friend's Bind at their cocoon is under
/// way, whether their window ran out meanwhile. The server's order of messages decides a rescue racing a window's end:
/// a Bind begun before the end still frees. A room with no one up left ends every window in it. Unity-free.
/// </summary>
internal sealed class RebindRooms {
    private sealed class DownState {
        public string Scene = "";
        public double Since;
        public ushort? Rescuer;
        public bool Expired;
    }

    private readonly Dictionary<ushort, DownState> _downed = new();
    private readonly Func<double> _clock;

    /// <param name="clock">Seconds, for how long a down has lasted (a test's own; else the machine's).</param>
    public RebindRooms(Func<double>? clock = null) =>
        _clock = clock ?? (() => Stopwatch.GetTimestamp() / (double) Stopwatch.Frequency);

    /// <summary>A player went down with these players up in the room (the room's players, less downed and watchers).</summary>
    public List<RebindNews> Down(ushort id, string scene, IReadOnlyCollection<ushort> upInRoom) {
        lock (_downed) {
            _downed[id] = new DownState { Scene = scene, Since = _clock() };
            return upInRoom.Any(p => !_downed.ContainsKey(p))
                ? [new RebindNews(RebindKind.Down, id, scene, 0)]
                : EndRoom(scene);
        }
    }

    /// <summary>A rescuer's Bind started at a downed friend's cocoon: the friend's window waits for it.</summary>
    public List<RebindNews> Begun(ushort rescuer, ushort target) {
        lock (_downed) {
            if (_downed.TryGetValue(target, out var down) && !_downed.ContainsKey(rescuer)) down.Rescuer = rescuer;
            return [];
        }
    }

    /// <summary>
    /// A rescuer's Bind freed a downed friend with this heal. A friend no longer downed here (their window ended before
    /// the Bind's start reached the server, or another player's Bind freed them first): the rescuer alone hears Failed,
    /// and their game gives the heal back (it went to no one; a 3+ player or a late-message edge).
    /// </summary>
    public List<RebindNews> Done(ushort rescuer, ushort target, byte heal, string scene = "") {
        lock (_downed) {
            if (_downed.ContainsKey(rescuer)) return [];
            if (!_downed.TryGetValue(target, out var down)) return [new RebindNews(RebindKind.Failed, rescuer, scene, heal)];
            _downed.Remove(target);
            return [new RebindNews(RebindKind.Freed, target, down.Scene, heal)];
        }
    }

    /// <summary>A rescuer's Bind freed no one (interrupted): a window that ran out meanwhile ends now.</summary>
    public List<RebindNews> Failed(ushort rescuer, ushort target) {
        lock (_downed) return Unpend(target, rescuer);
    }

    /// <summary>A downed player's window ran out: the down ends, unless a Bind at their cocoon is under way.</summary>
    public List<RebindNews> Expired(ushort target) {
        lock (_downed) {
            if (!_downed.TryGetValue(target, out var down)) return [];
            if (down.Rescuer != null) {
                down.Expired = true;
                return [];
            }

            _downed.Remove(target);
            return [new RebindNews(RebindKind.Ended, target, down.Scene, 0)];
        }
    }

    /// <summary>A downed player is up again without a rescue (a boss won while they were down).</summary>
    public List<RebindNews> Risen(ushort id) {
        lock (_downed) {
            if (!_downed.TryGetValue(id, out var down)) return [];
            _downed.Remove(id);
            return [new RebindNews(RebindKind.Freed, id, down.Scene, 0)];
        }
    }

    /// <summary>A room's players changed (one left, or went down in a boss fight): with no one up, its windows end.</summary>
    public List<RebindNews> Recheck(string scene, IReadOnlyCollection<ushort> upInRoom) {
        lock (_downed) return upInRoom.Any(p => !_downed.ContainsKey(p)) ? [] : EndRoom(scene);
    }

    /// <summary>
    /// A player left the room or the game: a downed one is dropped quietly (they quit, or their game passed the down
    /// on itself); a rescuer's Bind under way counts as failed.
    /// </summary>
    public List<RebindNews> Left(ushort id) {
        lock (_downed) {
            if (_downed.Remove(id)) return [];
            return _downed.Where(d => d.Value.Rescuer == id).Select(d => d.Key).ToList()
                .SelectMany(target => Unpend(target, id)).ToList();
        }
    }

    /// <summary>
    /// A player came into a room: its downs as news for them alone, each with its seconds gone (a third player who came
    /// in after a down saw no cocoon and could not free them).
    /// </summary>
    public List<RebindNews> DownsFor(string scene) {
        lock (_downed) {
            var now = _clock();
            return _downed.Where(d => d.Value.Scene == scene).OrderBy(d => d.Key)
                .Select(d => new RebindNews(RebindKind.Down, d.Key, scene, 0,
                    (byte) Math.Min(byte.MaxValue, Math.Max(0, now - d.Value.Since)))).ToList();
        }
    }

    /// <summary>The players downed in a room.</summary>
    public IReadOnlyCollection<ushort> DownedIn(string scene) {
        lock (_downed) return _downed.Where(d => d.Value.Scene == scene).Select(d => d.Key).ToList();
    }

    private List<RebindNews> Unpend(ushort target, ushort rescuer) {
        if (!_downed.TryGetValue(target, out var down) || down.Rescuer != rescuer) return [];
        down.Rescuer = null;
        if (!down.Expired) return [];
        _downed.Remove(target);
        return [new RebindNews(RebindKind.Ended, target, down.Scene, 0)];
    }

    private List<RebindNews> EndRoom(string scene) {
        var ended = _downed.Where(d => d.Value.Scene == scene).Select(d => d.Key).OrderBy(id => id).ToList();
        foreach (var id in ended) _downed.Remove(id);
        return ended.Select(id => new RebindNews(RebindKind.Ended, id, scene, 0)).ToList();
    }
}
