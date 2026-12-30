using System;

namespace SSMP.Game.Server;

/// <summary>
/// (0.3.54) An enemy's health as the server keeps it for whoever comes into the room later. Each game tells a change (from,
/// to) as it saw it, so two players hitting at the same time tell 1384 to 1304 and 1384 to 1376: the last one told was
/// kept, and the one who came back into Lost Lace's fight had her 80 too healthy to the end. The changes add up instead.
/// </summary>
internal static class EnemyHealth {
    /// <summary>
    /// The update to keep: the one that came, on the health kept so far. A change of nothing is the health itself (the
    /// game that runs the enemy says it as it takes it); a new scene host's numbers start over, an old one's come too late.
    /// </summary>
    /// <param name="kept">The kept update's bytes: int from, int to, uint epoch, the rest.</param>
    /// <param name="came">The new one's.</param>
    public static byte[] Keep(byte[] kept, byte[] came) {
        if (kept.Length < 12 || came.Length < 12) return came;
        int from = BitConverter.ToInt32(came, 0), to = BitConverter.ToInt32(came, 4);
        uint epoch = BitConverter.ToUInt32(came, 8), keptEpoch = BitConverter.ToUInt32(kept, 8);
        if (epoch < keptEpoch) return kept;
        if (epoch > keptEpoch || from == to) return came;
        var now = (byte[]) came.Clone();
        BitConverter.GetBytes(BitConverter.ToInt32(kept, 4) + to - from).CopyTo(now, 4);
        return now;
    }
}
