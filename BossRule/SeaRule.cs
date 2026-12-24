using System;
using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>(0.3.47) The host's clock as this game reckons it, from its answers: the round trip is halved. Which way a slow
/// one was slow cannot be told (a game loading a room holds its answer up), so the quickest of the last ten is believed.</summary>
internal sealed class ClockRule {
    private readonly Queue<(double Trip, double Ahead)> _answers = new();
    private double _ahead;

    public bool Known => _answers.Count > 0;

    public void Answered(double asked, double now, double host) {
        var trip = now - asked;
        _answers.Enqueue((trip, host + trip / 2 - now));
        if (_answers.Count > 10) _answers.Dequeue();
        _ahead = _answers.Min().Ahead;
    }

    /// <summary>The host's clock at this game's <paramref name="now"/>.</summary>
    public double At(double now) => now + _ahead;
}

/// <summary>(0.3.47) Where the sea is at a moment of the shared clock (<see cref="SharedSea"/>).</summary>
internal static class SeaRule {
    /// <summary>A loop's place moved to where it should be, the short way round, by <paramref name="most"/> at the most.</summary>
    public static double Toward(double place, double should, double period, double most) {
        var off = Wrap(should - place + period / 2, period) - period / 2;
        return Wrap(place + Math.Max(-most, Math.Min(most, off)), period);
    }

    /// <summary>The water shader scrolls its crests by <c>(... + Speed * time) * tiling + offset</c>: the offset that sets its time ahead.</summary>
    public static float Scroll(float offset, float tiling, float speed, double ahead) =>
        (float) Wrap(offset + speed * ahead * tiling, 1);

    /// <summary>The shader's ripple is <c>sin((z * depth + x) * frequency + speed * time)</c>: with no offset of its own, the
    /// depth factor that sets its time ahead for a strip lying at <paramref name="z"/>.</summary>
    public static float Depth(float depth, float frequency, float speed, float z, double ahead) =>
        Math.Abs(z * frequency) < 0.001f ? depth : (float) (depth + Wrap(speed * ahead, 2 * Math.PI) / (z * frequency));

    public static double Wrap(double value, double period) => value - Math.Floor(value / period) * period;
}
