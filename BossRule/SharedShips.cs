using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.3.47) The Armada's ships are at one place for everyone. Each game moved its own, from when it loaded the room and only
/// while they were in that player's view: a friend stood up to six units above or below the deck they were on, and hung from
/// rings that were elsewhere. The ships' and rings' way up and down, their bob on the wind and the fleet passing by behind them
/// now go by the shared clock (<see cref="SharedSea"/>).
/// </summary>
internal static class SharedShips {
    private const float CatchUp = 0.5f;   // how much faster or slower than its own pace a ship in view falls into step
    private const float Down = 5.4f;   // the longest way down again (Leave)
    private const int Appearing = 1, Holding = 2, Leaving = 4;

    private static readonly int ArriveId = Animator.StringToHash("Arrive"), LeaveId = Animator.StringToHash("Leave");
    private static readonly AccessTools.FieldRef<AirshipControl, Vector2> Way = AccessTools.FieldRefAccess<AirshipControl, Vector2>("movementTarget");
    private static readonly AccessTools.FieldRef<AirshipControl, AnimationCurve> Curve = AccessTools.FieldRefAccess<AirshipControl, AnimationCurve>("moveCurve");
    private static readonly AccessTools.FieldRef<AirshipControl, float> Duration = AccessTools.FieldRefAccess<AirshipControl, float>("moveDuration");
    private static readonly AccessTools.FieldRef<AirshipControl, bool> Climbed = AccessTools.FieldRefAccess<AirshipControl, bool>("isMovementPaused");
    private static readonly AccessTools.FieldRef<AirshipControl, bool> OutOfView = AccessTools.FieldRefAccess<AirshipControl, bool>("isForcedPaused");
    private static readonly AccessTools.FieldRef<FloatingPlatform, float> BobOffset = AccessTools.FieldRefAccess<FloatingPlatform, float>("overallSinOffset");
    private static readonly AccessTools.FieldRef<FloatingPlatform, float> BobSpeed = AccessTools.FieldRefAccess<FloatingPlatform, float>("moveSpeed");
    private static readonly AccessTools.FieldRef<PirateSubControlBg, float> Speed = AccessTools.FieldRefAccess<PirateSubControlBg, float>("currentSpeed");
    private static readonly AccessTools.FieldRef<PirateSubControlBg, float> TimeLeft = AccessTools.FieldRefAccess<PirateSubControlBg, float>("timeLeftInState");
    private static readonly AccessTools.FieldRef<PirateSubControlBg, int> State = AccessTools.FieldRefAccess<PirateSubControlBg, int>("currentState");
    private static readonly AccessTools.FieldRef<PirateSubControlBg, Animator> Art = AccessTools.FieldRefAccess<PirateSubControlBg, Animator>("animator");

    private sealed class Passing {
        public PirateSubControlBg Ship = null!;
        public Passage? Passage;
        public float X, Arrival;   // where it came up, and how long that takes
    }

    private static readonly List<(FloatingPlatform Part, float Own)> Bobs = new();
    private static PirateSubsSequenceBg? _sequence;
    private static Passing[] _fleet = [];

    public static void Patch(Harmony harmony) {
        harmony.Patch(AccessTools.Method(typeof(AirshipControl), "MoveRoutine"),
            prefix: new HarmonyMethod(typeof(SharedShips), nameof(MovePrefix)));
        harmony.Patch(AccessTools.Method(typeof(FloatingPlatform), "Start"),
            postfix: new HarmonyMethod(typeof(SharedShips), nameof(BobPostfix)));
        harmony.Patch(AccessTools.Method(typeof(PirateSubsSequenceBg), "Update"),
            prefix: new HarmonyMethod(typeof(SharedShips), nameof(FleetPrefix)));
    }

    public static bool MovePrefix(AirshipControl __instance, ref IEnumerator __result) {
        __result = Move(__instance);
        return false;
    }

    /// <summary>The game's own routine, but for the clock: alone, a ship starts as it is first seen and waits out of view.</summary>
    private static IEnumerator Move(AirshipControl ship) {
        Vector2 from = ship.transform.position, to = from + Way(ship);
        float duration = Duration(ship), elapsed = 0f;
        var placed = false;
        var wait = new WaitForFixedUpdate();
        while (true) {
            if (Climbed(ship) || OutOfView(ship) && SharedSea.Clock == null) {
                yield return wait;
                continue;
            }

            ship.transform.SetPosition2D(Vector2.Lerp(from, to, Curve(ship).Evaluate(elapsed / duration)));
            yield return wait;
            elapsed += Time.fixedDeltaTime;
            if (SharedSea.Clock is not { } clock) continue;
            elapsed = (float) SeaRule.Toward(elapsed, SeaRule.Wrap(clock, duration), duration,
                placed && !OutOfView(ship) && !SharedSea.Jumping ? Time.fixedDeltaTime * CatchUp : duration);
            placed = true;
        }
    }

    // each keeps a moment of its own, or the ships would all bob as one: drawn from its place in the room, not at random
    public static void BobPostfix(FloatingPlatform __instance) {
        Bobs.RemoveAll(b => b.Part == null);
        if (BobSpeed(__instance) > 0f) Bobs.Add((__instance, RoomSeed.Of(0, PathOf(__instance.transform)) % 1000 / 1000f));
    }

    public static void Tick() {
        if (SharedSea.Clock is not { } clock) return;
        foreach (var (part, own) in Bobs) {
            if (part != null) BobOffset(part) = own + (float) SeaRule.Wrap(clock - Time.timeAsDouble, 2 * Math.PI / BobSpeed(part));
        }
    }

    public static bool FleetPrefix(PirateSubsSequenceBg __instance, PirateSubControlBg[] ___childSubs, Transform ___mainCamTrans) {
        if (SharedSea.Clock is not { } clock) {
            _sequence = null;
            return true;
        }

        if (_sequence != __instance) {
            _sequence = __instance;
            // the game shuffles its own list as it goes
            _fleet = ___childSubs.OrderBy(s => s.name, StringComparer.Ordinal).Select(s => new Passing { Ship = s }).ToArray();
        }

        for (var i = 0; i < _fleet.Length; i++) {
            var passing = _fleet[i];
            var ship = passing.Ship;
            if (passing.Passage is not { } passage || clock >= passage.Next || clock < passage.Start) {
                passage = passing.Passage = FleetRule.Of(i, _fleet.Length, clock, SharedRooms.Session ?? 0);
                passing.Arrival = 0f;
                ship.gameObject.SetActive(false);
            }

            var age = (float) (clock - passage.Start);
            if (!ship.gameObject.activeSelf) {
                if (passing.Arrival > 0f && age >= passing.Arrival + passage.Stay) continue;   // gone by
                // friends more than a screen or two apart as it came up each see it pass by themselves: only the backdrop
                passing.X = FleetRule.Place(passage.Spot, ___mainCamTrans.position.x);
                Appear(passing, passage, age);
            }

            ship.transform.SetPositionX(passing.X + passage.Speed * age);
            if (State(ship) == Holding) TimeLeft(ship) = passing.Arrival + passage.Stay - age;
            if (age > passing.Arrival + passage.Stay + Down) ship.gameObject.SetActive(false);   // a stuttering game's own count runs late
        }

        return false;
    }

    private static void Appear(Passing passing, Passage passage, float age) {
        var ship = passing.Ship;
        ship.gameObject.SetActive(true);   // comes up from its start, at a speed drawn at random
        Speed(ship) = passage.Speed;
        var art = Art(ship);
        art.Update(0f);
        passing.Arrival = art.GetCurrentAnimatorStateInfo(0).length;
        var left = age - passing.Arrival - passage.Stay;
        if (left < 0f) {
            art.Play(ArriveId, 0, Mathf.Min(age / passing.Arrival, 1f));
            State(ship) = age < passing.Arrival ? Appearing : Holding;
            TimeLeft(ship) = passing.Arrival - age;
            return;
        }

        // already on its way down as this game came in
        art.Play(LeaveId, 0, 0f);
        art.Update(0f);
        var length = art.GetCurrentAnimatorStateInfo(0).length;
        art.Play(LeaveId, 0, Mathf.Min(left / length, 1f));
        State(ship) = Leaving;
        TimeLeft(ship) = length - left;   // none left: the game's next step puts it away
    }

    private static string PathOf(Transform t) => (t.parent == null ? "" : PathOf(t.parent)) + "/" + t.name;
}
