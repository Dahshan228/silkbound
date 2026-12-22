using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game.Server;

/// <summary>
/// (coop) Whether anyone still plays a room. A player whose death reload is under way stays in it for the others, but a
/// room with only such players is a lost fight: the next one in gets it fresh.
/// </summary>
internal static class RoomOccupancy {
    /// <param name="othersDead">For each other player in the room, whether they died there and are not back yet.</param>
    public static bool IsPlayed(IEnumerable<bool> othersDead) => othersDead.Any(dead => !dead);
}
