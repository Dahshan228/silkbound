using System;
using SSMP.Game.Client.Entity;
using Xunit;

public class EntitySpawnRulesTests {
    [Theory]
    [InlineData("GrassBall", "Grass Ball")]
    [InlineData("WoodWasp", "Shellwood Wasp")]
    [InlineData("Gloomsac", "Gloomfly")]
    [InlineData("GloomflyCocoon", null)]
    [InlineData("SongAutomatonTiny", "Song Automaton Tiny")]
    [InlineData("Lampbearer", "Lightbearer")]
    [InlineData("ShellwoodHive", null)]
    [InlineData("MossBoneCocoon", null)]
    public void Only_supported_spawn_types_choose_their_native_prefab(string type, string? expected) =>
        Assert.Equal(expected, EntitySpawnRules.PrefabName(Enum.Parse<EntityType>(type)));

    [Theory]
    [InlineData("WoodWasp", false, true)]
    [InlineData("WoodWasp", true, false)]
    [InlineData("Gloomsac", false, true)]
    [InlineData("Gloomsac", true, false)]
    [InlineData("SongAutomatonTiny", false, true)]
    [InlineData("Lampbearer", false, true)]
    [InlineData("GrassBall", false, false)]
    [InlineData("ShellwoodHive", false, false)]
    public void Only_early_created_wasps_and_gloomflies_wait_for_the_room_role(string type, bool known, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.WaitsForSceneRole(Enum.Parse<EntityType>(type), known));

    [Theory]
    [InlineData("Lampbearer", "Lightbearer(Clone)", true)]
    [InlineData("Lampbearer", "Lightbearer", true)]
    [InlineData("Lampbearer", "Lightbearer Globe Projectile(Clone)", false)]
    [InlineData("Gloomsac", "Gloomfly(Clone)", true)]
    [InlineData("WoodWasp", "Shellwood Wasp (2)(Clone)", true)]
    [InlineData("GrassBall", "Grass Ball(Clone)(Clone)", true)]
    [InlineData("ShellwoodHive", "Shellwood Hive", false)]
    public void Only_the_prefab_itself_is_shared_as_a_spawn(string type, string name, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.Builds(Enum.Parse<EntityType>(type), name));

    [Fact]
    public void Unknown_wire_type_cannot_spawn_an_arbitrary_prefab() =>
        Assert.Null(EntitySpawnRules.PrefabName((EntityType)ushort.MaxValue));
}
