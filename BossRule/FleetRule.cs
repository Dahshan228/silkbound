using System;

namespace BossRule;

/// <summary>(0.3.47) One ship passing by behind the Armada, drawn alike in every game (<see cref="SharedShips"/>): when it
/// comes up and the next one of its kind does, by the shared clock; where, how fast it sails and how long it stays up.</summary>
internal sealed class Passage {
    public double Start, Next;
    public float Spot, Speed, Stay;
}

/// <summary>(0.3.47) The passages follow from the clock alone, so a game that comes in late knows what is out there. The numbers
/// are the game's own (PirateSubsSequenceBg, PirateSubControlBg): a ship every 2.5 to 9 s, 20 to 100 to the camera's right.</summary>
internal static class FleetRule {
    public const float From = 20f, Width = 80f;
    private const double Every = 5.75, Spread = 3.25;

    /// <summary>The latest passage of ship <paramref name="ship"/> of <paramref name="ships"/>, who take turns.</summary>
    public static Passage Of(int ship, int ships, double clock, int session) {
        var turn = (long) Math.Floor(clock / Every);
        turn -= ((turn - ship) % ships + ships) % ships;
        if (Start(turn, session, out _) > clock) turn -= ships;
        var start = Start(turn, session, out var draw);
        return new Passage {
            Start = start, Next = Start(turn + ships, session, out _), Spot = (float) draw.NextDouble() * Width,
            Speed = -5f - 15f * (float) draw.NextDouble(), Stay = 10f + 5f * (float) draw.NextDouble()
        };
    }

    /// <summary>The spot in the world, one in every 80, that lies ahead of the camera: two cameras side by side see it at one place.</summary>
    public static float Place(float spot, float camera) => camera + From + (float) SeaRule.Wrap(spot - camera - From, Width);

    private static double Start(long turn, int session, out Random draw) {
        draw = new Random(RoomSeed.Of(session, "ship" + turn));
        return turn * Every + draw.NextDouble() * Spread;
    }
}
