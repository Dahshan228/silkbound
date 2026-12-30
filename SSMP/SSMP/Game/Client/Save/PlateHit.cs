using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SSMP.Game.Client.Save;

/// <summary>
/// (0.3.53) A floor plate that stays down (<see cref="PersistentPressurePlate"/>), pressed in another player's game, goes
/// down here as under a hero: its sound, its gates' opening, and the event it tells its room. Loading the value set it
/// down without a word: the three shrines' plates in Verdania's Clover_18 tell the fountains to look for all three, so the
/// other player's stone never turned to show the next plate, and nobody could leave (Nexus, 2026-12-30).
/// </summary>
internal static class PlateHit {
    private static readonly FieldInfo Activated = AccessTools.Field(typeof(PersistentPressurePlate), "activated");
    private static readonly FieldInfo ConnectedGates = AccessTools.Field(typeof(PersistentPressurePlate), "connectedGates");
    private static readonly FieldInfo Body = AccessTools.Field(typeof(PressurePlateBase), "col");
    private static readonly FieldInfo DropSound = AccessTools.Field(typeof(PressurePlateBase), "dropSound");
    private static readonly MethodInfo PlaySound = AccessTools.Method(typeof(PressurePlateBase), "PlaySound");
    private static readonly MethodInfo StartDrop = AccessTools.Method(typeof(PressurePlateBase), "StartDrop");

    /// <summary>Down already, or on its way (this game's own hero, or this).</summary>
    public static bool IsDown(PersistentPressurePlate plate) =>
        (bool) Activated.GetValue(plate) || Body.GetValue(plate) is Collider2D { enabled: false };

    /// <summary>The room's plate that opens gate, or null.</summary>
    public static PersistentPressurePlate? PlateOf(GameObject gate) {
        foreach (var plate in Object.FindObjectsByType<PersistentPressurePlate>(FindObjectsSortMode.None)) {
            if (plate.gameObject.scene != gate.scene) continue;
            if (plate.fsmGates != null && System.Array.Exists(plate.fsmGates, f => f && f.gameObject == gate) ||
                ConnectedGates.GetValue(plate) is UnlockablePropBase[] props && System.Array.Exists(props, p => p && p.gameObject == gate)) {
                return plate;
            }
        }

        return null;
    }

    public static void Play(PersistentPressurePlate plate) {
        PlaySound.Invoke(plate, [DropSound.GetValue(plate)]);
        StartDrop.Invoke(plate, [true]);
    }
}
