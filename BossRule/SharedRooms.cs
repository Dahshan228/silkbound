using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BossRule;

/// <summary>
/// (0.3.46) A room the game makes up at random is the same room for everyone. The Mist's platforms and traps (its Level and
/// Trap Sets), its silkflies and where each of its doors leads were drawn by each game for itself: a friend stood on ground
/// the other's game did not have, and two players through one door came out in different rooms. The server draws one number
/// for the session, and each of these draws starts from it and the room.
/// </summary>
internal static class SharedRooms {
    /// <summary>The session's number; null while not connected (the game draws as it always does).</summary>
    public static int? Session;

    private static readonly MethodInfo SetRandom = AccessTools.PropertySetter(typeof(GameManager), nameof(GameManager.SceneSeededRandom));

    public static void Patch(Harmony harmony) {
        harmony.Patch(AccessTools.Method(typeof(GameManager), nameof(GameManager.SetupSceneRefs)),
            postfix: new HarmonyMethod(typeof(SharedRooms), nameof(RoomPostfix)));
        harmony.Patch(AccessTools.Method(typeof(ActivateRandomChildren), "OnEnable"),
            prefix: new HarmonyMethod(typeof(SharedRooms), nameof(ChildrenPrefix)),
            postfix: new HarmonyMethod(typeof(SharedRooms), nameof(ChildrenPostfix)));
        harmony.Patch(AccessTools.Method(typeof(MazeController), nameof(MazeController.Activate)),
            prefix: new HarmonyMethod(typeof(SharedRooms), nameof(MazePrefix)),
            postfix: new HarmonyMethod(typeof(SharedRooms), nameof(MazePostfix)));
    }

    public static void RoomPostfix(GameManager __instance) {
        if (Session is { } session) Use(__instance, new System.Random(RoomSeed.Of(session, __instance.sceneName)));
    }

    // these wake with the room, before its seed is drawn, and in no promised order: each has its own draw
    public static void ChildrenPrefix(ActivateRandomChildren __instance, out System.Random? __state) {
        __state = null;
        if (Session is not { } session || GameManager.SilentInstance is not { } game) return;
        __state = game.SceneSeededRandom;
        Use(game, new System.Random(RoomSeed.Of(session, __instance.gameObject.scene.name + PathOf(__instance.transform))));
    }

    public static void ChildrenPostfix(System.Random? __state) {
        if (__state != null && GameManager.SilentInstance is { } game) Use(game, __state);
    }

    // the doors go by how far the hero has come (each player's own count): friends who came the same way find the same doors
    public static void MazePrefix(MazeController __instance, out Random.State? __state) {
        __state = null;
        if (Session is not { } session) return;
        __state = Random.state;
        Random.InitState(RoomSeed.Of(session, __instance.gameObject.scene.name + PlayerData.instance.CorrectMazeDoorsEntered));
    }

    public static void MazePostfix(Random.State? __state) {
        if (__state is { } saved) Random.state = saved;
    }

    private static void Use(GameManager game, System.Random random) => SetRandom.Invoke(game, [random]);

    private static string PathOf(Transform t) => (t.parent == null ? "" : PathOf(t.parent)) + "/" + t.name;
}
