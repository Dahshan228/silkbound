using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game.Client.Save;

/// <summary>
/// (0.3.47) Numbered arrivals, taken in the order they were sent. What a lost UDP packet held goes out again behind
/// newer data, so two save updates sent close together could be applied the wrong way round: a refused moss berry's
/// put-back (the server's 10) before the +1 it already had in it (11), or a value's older change last. Used by a game
/// for the server's updates and by the server for each player's. Kept free of Unity types so it can be tested without
/// the game.
/// </summary>
/// <param name="first">The number of the first one sent, or null to start at the first that arrives.</param>
internal sealed class InOrder<T>(ulong? first = null) {
    /// <summary>
    /// How long one waits for those sent before it: several resends (a loss is noticed after twice the round trip),
    /// but not for good, as one sent before the receiver was listening never comes.
    /// </summary>
    public const double WaitSeconds = 2;

    private readonly SortedDictionary<ulong, (T Item, double Arrived)> _waiting = new();
    private ulong? _next = first;

    /// <summary>Whether any are waiting.</summary>
    public bool Waiting => _waiting.Count > 0;

    /// <summary>One arrived. The same number twice while it waits counts once.</summary>
    public void Add(ulong number, T item, double now) {
        if (!_waiting.ContainsKey(number)) _waiting[number] = (item, now);
    }

    /// <summary>
    /// Take the next one that may be applied: the next in order, one that waited long enough, or one that comes after
    /// its place was given up (late is better than never).
    /// </summary>
    public bool TryTake(double now, out ulong number, out T item) {
        number = 0;
        item = default!;
        if (_waiting.Count == 0) return false;

        var (lowest, (waiting, arrived)) = _waiting.First();
        if (_next is { } next && lowest > next && now - arrived < WaitSeconds) return false;

        _waiting.Remove(lowest);
        if (_next is not { } at || lowest >= at) _next = lowest + 1;
        number = lowest;
        item = waiting;
        return true;
    }
}