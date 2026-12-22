namespace BossRule;

/// <summary>(0.3.46) The seed of a random draw every game makes alike (<see cref="SharedRooms"/>): the session's number and
/// what is drawn. Its own hash (FNV-1a): string.GetHashCode is not promised to be the same in two games.</summary>
internal static class RoomSeed {
    public static int Of(int session, string what) {
        unchecked {
            var hash = 2166136261u ^ (uint) session;
            foreach (var c in what) hash = (hash ^ c) * 16777619u;
            return (int) (hash & int.MaxValue);
        }
    }
}
