using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

internal static class EntitySpawnRules {
    internal static string? PrefabName(EntityType type) => type switch {
        EntityType.GrassBall => "Grass Ball",
        EntityType.WoodWasp when SpawnsHiveWasps() => "Shellwood Wasp",
        EntityType.Gloomsac => "Gloomfly",
        EntityType.SongAutomatonTiny => "Song Automaton Tiny",
        _ => null
    };

    internal static bool WaitsForSceneRole(EntityType type, bool roleKnown) =>
        !roleKnown && (type == EntityType.WoodWasp && SpawnsHiveWasps() || type is EntityType.Gloomsac or EntityType.SongAutomatonTiny);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SpawnsHiveWasps() => true;
}
