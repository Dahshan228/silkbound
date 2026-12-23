using System;
using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// (Silkbound) The math of the F4 player list: how many signal bars a ping fills, its text, whether a ping is still
/// fresh, the rows' order (the local player's first, then the others by join id), who carries the Host tag, and the
/// overlay's fade. Unity-free (no UnityEngine types), so BossRule.Tests compiles and checks it on its own.
/// </summary>
internal static class PlayerListLayout {
    /// <summary>A ping older than this many seconds is not shown: its row reads "-" with no bars.</summary>
    public const float StaleAfter = 6f;

    /// <summary>How long the overlay's fade-in takes, in seconds.</summary>
    public const float OpenSeconds = 0.18f;

    /// <summary>How long the overlay's fade-out takes, in seconds.</summary>
    public const float CloseSeconds = 0.14f;

    /// <summary>
    /// The signal bars a ping fills (of 4): 40 ms or better all four, then three to 80, two to 150, one beyond; no
    /// measurement (0 or less) fills none.
    /// </summary>
    public static int Bars(int milliseconds) {
        if (milliseconds <= 0) return 0;
        if (milliseconds <= 40) return 4;
        if (milliseconds <= 80) return 3;
        if (milliseconds <= 150) return 2;
        return 1;
    }

    /// <summary>A ping's text: its milliseconds, or "-" when there is none.</summary>
    public static string Text(int milliseconds) => milliseconds <= 0 ? "-" : milliseconds + " ms";

    /// <summary>Whether a ping received at <paramref name="at"/> is too old to show at <paramref name="now"/>.</summary>
    public static bool IsStale(float now, float at, float staleAfter = StaleAfter) => now - at > staleAfter;

    /// <summary>One player's fresh ping, or null when none came or the last one is stale.</summary>
    public static int? Fresh(ushort id, IReadOnlyDictionary<ushort, (ushort Milliseconds, float At)> pings,
        float now, float staleAfter = StaleAfter) =>
        pings.TryGetValue(id, out var ping) && !IsStale(now, ping.At, staleAfter) ? ping.Milliseconds : null;

    /// <summary>
    /// The F4 list's rows in display order: the local player's own row first (Self true, Id unused), then every other
    /// player by join id, each id once. SSMP's player collection leaves the local player out, but a repeated id
    /// still never doubles a row.
    /// </summary>
    public static (bool Self, ushort Id)[] Rows(IEnumerable<ushort> others) {
        var ids = others.Distinct().OrderBy(id => id).ToArray();
        var rows = new (bool Self, ushort Id)[ids.Length + 1];
        rows[0] = (true, 0);
        for (var i = 0; i < ids.Length; i++) rows[i + 1] = (false, ids[i]);
        return rows;
    }

    /// <summary>Keeps the host ids: a ping that said Host adds its sender, one that did not clears them.</summary>
    public static void NoteHost(HashSet<ushort> hosts, ushort id, bool host) {
        if (host) hosts.Add(id);
        else hosts.Remove(id);
    }

    /// <summary>
    /// Whether a row shows the HOST tag: the local row when this game hosts the session, another player's while
    /// their fresh ping said Host.
    /// </summary>
    public static bool ShowHost(bool self, bool hosting, ushort id, ICollection<ushort> hosts) =>
        self ? hosting : hosts.Contains(id);

    /// <summary>
    /// The fade value after <paramref name="dt"/> seconds: toward 1 while it opens, toward 0 while it closes, never
    /// past either. Opening is slower than closing, and a reversal carries on from the current value.
    /// </summary>
    public static float Animate(float value, bool open, float dt) {
        var step = dt / (open ? OpenSeconds : CloseSeconds);
        return open ? Math.Min(1f, value + step) : Math.Max(0f, value - step);
    }

    /// <summary>The fade value eased (smoothstep): a gentle cubic from nothing to full.</summary>
    public static float Ease(float value) => value * value * (3f - 2f * value);
}
