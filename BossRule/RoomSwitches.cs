using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using SSMP.Util;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRule;

/// <summary>
/// (Silkbound) A room's switches that nothing saves work in every game in the room: a floor plate that comes up again
/// (<see cref="TempPressurePlate"/>: it calls a lift, opens the docks' steam doors, starts a music box), a lift set off
/// from inside (<see cref="LiftControl"/>), Bone_16's carriage (<see cref="ManualLift"/>) and the bells of a music box
/// (<see cref="BouncePodSequence"/>), a balloon that wobbles as it is struck (<see cref="BounceBalloon"/>). Each worked for its own game's hero only: the friend saw the other hero ride up
/// through a lift that stood still, and a closed door stayed closed. The game whose hero worked it tells the others, and
/// their own switch does what it does for a hero.
/// </summary>
internal static class RoomSwitches {
    /// <summary>Sends a switch this game's hero worked (null while not connected).</summary>
    public static Action<RoomSwitch>? Send;

    private static readonly HashSet<TempPressurePlate> Pressed = []; // going down for another game's hero: not sent back
    private static bool _applying;

    private static readonly AccessTools.FieldRef<PressurePlateBase, Collider2D> PlateBody =
        AccessTools.FieldRefAccess<PressurePlateBase, Collider2D>("col");
    private static readonly AccessTools.FieldRef<BouncePodSequence, BouncePod[]> Bells =
        AccessTools.FieldRefAccess<BouncePodSequence, BouncePod[]>("pods");
    private static readonly AccessTools.FieldRef<BounceBalloon, bool> Inflated =
        AccessTools.FieldRefAccess<BounceBalloon, bool>("isInflated");
    private static readonly AccessTools.FieldRef<BounceBalloon, Animator> BalloonArt =
        AccessTools.FieldRefAccess<BounceBalloon, Animator>("animator");
    private static readonly AccessTools.FieldRef<BounceBalloon, AudioEventRandom> BalloonSound =
        AccessTools.FieldRefAccess<BounceBalloon, AudioEventRandom>("bounceSound");
    private static readonly AccessTools.FieldRef<BounceBalloon, ParticleSystemPool> BalloonPuff =
        AccessTools.FieldRefAccess<BounceBalloon, ParticleSystemPool>("hitParticles");

    public static void Patch(Harmony harmony) {
        void Before(Type type, string method, string prefix) => harmony.Patch(AccessTools.Method(type, method),
            prefix: new HarmonyMethod(typeof(RoomSwitches), prefix));
        void After(Type type, string method, string postfix) => harmony.Patch(AccessTools.Method(type, method),
            postfix: new HarmonyMethod(typeof(RoomSwitches), postfix));

        Before(typeof(TempPressurePlate), "PreActivate", nameof(PlatePrefix));
        Before(typeof(LiftControl), nameof(LiftControl.MoveToStop), nameof(LiftPrefix));
        After(typeof(ManualLift), "UpdateDirection", nameof(CarriagePostfix));
        After(typeof(BouncePod), "SendBounceHit", nameof(BellPostfix));
        After(typeof(BouncePod), "SendInertHit", nameof(BellPostfix));
        Before(typeof(BounceBalloon), nameof(BounceBalloon.Hit), nameof(BalloonPrefix));
    }

    private static void Tell(SwitchKind kind, Component thing, int value = 0, float at = 0f) {
        if (_applying || Send == null) return;
        var place = thing.transform.position;
        Send(new RoomSwitch {
            Scene = thing.gameObject.scene.name, Kind = kind, Path = PathOf(thing.transform), X = place.x, Y = place.y,
            Value = (short) value, At = at
        });
        Debug.Log($"[BossRule] Switch worked here: {kind} {thing.name} {value} ({thing.gameObject.scene.name})");
    }

    /// <summary>A plate is down, its gate's delay to come: one pressed silently (its lift's stop) is already active.</summary>
    public static void PlatePrefix(TempPressurePlate __instance, bool ___isActivated) {
        if (!___isActivated && !Pressed.Remove(__instance)) Tell(SwitchKind.Plate, __instance);
    }

    /// <summary>A lift sets off with this game's hero inside (one a plate calls is the plate's business).</summary>
    public static void LiftPrefix(LiftControl __instance, int stopIndex, bool isControllingCamera, bool ___isUnlocked) {
        if (isControllingCamera && ___isUnlocked) Tell(SwitchKind.Lift, __instance, stopIndex);
    }

    /// <summary>A button of the carriage went down or up under this game's hero.</summary>
    public static void CarriagePostfix(ManualLift __instance, bool overrideCall, int ___previousInputDirection, float ___currentPosT) {
        if (overrideCall) Tell(SwitchKind.Carriage, __instance, ___previousInputDirection, ___currentPosT);
    }

    /// <summary>A bell of a music box was struck by this game's hero.</summary>
    public static void BellPostfix(BouncePod __instance) {
        if (_applying || Send == null || __instance.GetComponentInParent<BouncePodSequence>(true) is not { } box) return;
        Tell(SwitchKind.Bell, box, Array.IndexOf(Bells(box), __instance));
    }

    /// <summary>A balloon was struck by this game's hero: it stood still under a friend bouncing on it.</summary>
    public static void BalloonPrefix(BounceBalloon __instance, HitInstance damageInstance) {
        if (damageInstance.IsHeroDamage && !RemoteAttackComponent.IsRemoteAttack(damageInstance.Source) && Inflated(__instance) &&
            !__instance.PreventBounce) {
            Tell(SwitchKind.Balloon, __instance);
        }
    }

    /// <summary>Another game's hero worked a switch: this game's own one does the same.</summary>
    public static void Received(RoomSwitch packet) {
        if (packet.Scene != GameManager.SilentInstance?.sceneName) return;
        _applying = true;
        try {
            switch (packet.Kind) {
                case SwitchKind.Plate when Find<TempPressurePlate>(packet) is { } plate: Press(plate); break;
                case SwitchKind.Lift when Find<LiftControl>(packet) is { } lift:
                    // the camera is the lift's only for a hero aboard
                    lift.MoveToStop(packet.Value, Aboard(lift));
                    break;
                case SwitchKind.Carriage when Find<ManualLift>(packet) is { } carriage: Drive(carriage, packet); break;
                case SwitchKind.Bell when Find<BouncePodSequence>(packet) is { } box: Strike(box, packet.Value); break;
                case SwitchKind.Balloon when Find<BounceBalloon>(packet) is { } balloon: Wobble(balloon); break;
                default: return;
            }

            Debug.Log($"[BossRule] Switch worked in another game: {packet.Kind} {packet.Path} {packet.Value} ({packet.Scene})");
        } catch (Exception e) {
            Debug.LogWarning($"[BossRule] A switch another game worked did not work here: {packet.Kind} {packet.Path}: {e.GetBaseException()}");
        } finally {
            _applying = false;
        }
    }

    private static void Press(TempPressurePlate plate) {
        // down already, or going down under this game's own hero
        if (PlateBody(plate) is not { enabled: true }) return;
        Pressed.RemoveWhere(p => !p);
        Pressed.Add(plate);
        var self = Traverse.Create(plate);
        self.Method("PlaySound", self.Field("dropSound").GetValue<AudioClip>()).GetValue();
        self.Method("StartDrop", true).GetValue();
    }

    private static void Drive(ManualLift carriage, RoomSwitch packet) {
        var self = Traverse.Create(carriage);
        self.Field("currentPosT").SetValue(packet.At);
        self.Field("isLeftPressed").SetValue(packet.Value < 0);
        self.Field("isRightPressed").SetValue(packet.Value > 0);
        self.Method("UpdateDirection", true).GetValue();
    }

    // as BouncePod.DoInertHit: the bell rings and tells its music box, with no push for this game's hero
    private static void Strike(BouncePodSequence box, int index) {
        var bells = Bells(box);
        if (index < 0 || index >= bells.Length || !bells[index]) return;
        AccessTools.Method(typeof(BouncePod), "DoInertHit").Invoke(bells[index], [true, AttackTypes.Generic]);
    }

    // what BounceBalloon.Hit shows, with no bounce for this game's hero
    private static void Wobble(BounceBalloon balloon) {
        if (!Inflated(balloon)) return;
        if (BalloonArt(balloon) is { } art && art) art.Play("Bounce", 0, 0f);
        BalloonSound(balloon).SpawnAndPlayOneShot(balloon.transform.position);
        if (BalloonPuff(balloon) is { } puff && puff) puff.PlayParticles();
    }

    private static bool Aboard(LiftControl lift) =>
        HeroController.SilentInstance is { } hero && hero.transform.IsChildOf(lift.transform);

    /// <summary>The same thing in this game: the same path, the nearest of several with one name.</summary>
    private static T? Find<T>(RoomSwitch packet) where T : Component =>
        Object.FindObjectsByType<T>(FindObjectsSortMode.None)
            .Where(thing => PathOf(thing.transform) == packet.Path)
            .OrderBy(thing => ((Vector2) thing.transform.position - new Vector2(packet.X, packet.Y)).sqrMagnitude)
            .FirstOrDefault();

    private static string PathOf(Transform transform) =>
        transform.parent == null ? transform.name : PathOf(transform.parent) + "/" + transform.name;
}
