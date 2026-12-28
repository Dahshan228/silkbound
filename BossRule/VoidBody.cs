using System;

namespace BossRule;

/// <summary>
/// Whether one enemy was hurt yet: only an unhurt one's health is raised. Unity-free.
/// </summary>
internal sealed class VoidBody {
    private int? _given;
    private int _seen;
    private bool _hurt;

    /// <summary>
    /// In the game that runs the enemy: the health to give it now, or null to leave it. <paramref name="full"/> is its
    /// health in the game alone, <paramref name="target"/> with the players here. Never lowered (the copies show a drop as
    /// a hit), and never raised once it lost any (a friend walking in healed no one).
    /// </summary>
    public int? Raise(int hp, int full, int target) {
        if (_hurt) return null;
        if (_given is { } given ? hp != given : hp != full && hp != target) {
            _hurt = true;
            return null;
        }

        _given = Math.Max(hp, target);
        return target > hp ? target : null;
    }

    /// <summary>In a game that follows the enemy: its copy's health, so a takeover knows a hurt one.</summary>
    public void Watch(int hp) {
        if (hp < _seen) _hurt = true;
        _seen = Math.Max(_seen, hp);
    }
}
