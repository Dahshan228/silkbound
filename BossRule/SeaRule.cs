using System;

namespace BossRule;

/// <summary>(0.3.47) The host's clock as this game reckons it, from its answers: each one's own round trip is halved.</summary>
internal sealed class ClockRule {
    private double _best;
    private double _ahead;

    public bool Known { get; private set; }

    /// <summary>An answer that took much longer than the best is passed over: which way it was slow cannot be told. The
    /// mark eases each time, so a connection that got worse is believed again.</summary>
    public void Answered(double asked, double now, double host) {
        var trip = now - asked;
        if (Known && trip > _best * 1.5 + 0.02) {
            _best = _best * 1.2 + 0.005;
            return;
        }

        _best = Known ? Math.Min(_best, trip) : trip;
        _ahead = host + trip / 2 - now;
        Known = true;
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
