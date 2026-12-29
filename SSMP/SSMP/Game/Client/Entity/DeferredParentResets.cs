using System;
using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (Sea of Sorrow) Unity refuses a parent change under an object while it is being deactivated ("Cannot set the parent
/// of the GameObject 'Start Pos Marker' while activating or deactivating the parent GameObject 'Bay Pirate Cannon'"):
/// the mod hides a room's original enemy before its FSM has started, the disable event starts it, and its Init's
/// SetParent (GamePatcher.OnSetParentEnter) is queued here and run once the object is hidden. Only the mod's own
/// hiding defers: the game's own deactivations run as before.
/// </summary>
internal static class DeferredParentResets {
    private static readonly DeferredParentResetQueue Queue = new();

    /// <summary>Whether the mod is hiding an object right now (GamePatcher's SetParent hook queues then).</summary>
    public static bool IsDeferring => Queue.IsDeferring;

    /// <summary>Sets an entity object's activity; a deactivation's parent changes run after it.</summary>
    public static void SetActive(GameObject gameObject, bool active) {
        if (active) {
            gameObject.SetActive(true);
            return;
        }

        HoldStarts(gameObject);
        using (Queue.DeferOnDisable()) {
            gameObject.SetActive(false);
        }

        Queue.Flush(ex => Logger.Warn($"Deferred parent reset failed: {ex.Message}"));
    }

    /// <summary>
    /// (0.3.52) PlayMaker starts an FSM that has not started yet as its object is switched off, and Unity's Start starts it
    /// again once it is on: its first states ran twice. The first run had taken the enemy's markers out of it, so the second
    /// found none (a Rosary Thief's Leave Range, a Bone Circler's Home, a Bone Thumper's slam dust), and while an object is
    /// being switched off no parent can be set, so each barnacle's tendril measured its tip from the wrong place and caught
    /// 9 units down instead of 24. One that counts as finished is left alone; its object's switching on takes that back, and
    /// it starts once, as in a game played alone.
    /// </summary>
    private static void HoldStarts(GameObject gameObject) {
        foreach (var fsm in gameObject.GetComponentsInChildren<PlayMakerFSM>()) {
            // not one the room keeps off (Unity lists an object's own, on or off): a caged Giant Flea's first step breaks its
            // cage, for everyone
            if (!fsm.isActiveAndEnabled || fsm.Fsm is not { Started: false }) continue;
            if (!LoadOrder.ContainsKey(fsm)) {
                foreach (var on in PlayMakerFSM.FsmList) if (!LoadOrder.ContainsKey(on)) LoadOrder.Add(on, LoadOrder.Count);
            }

            fsm.Fsm.Finished = true;
        }
    }

    /// <summary>When each FSM came on as the room loaded: Unity starts and updates them in that order.</summary>
    private static readonly Dictionary<PlayMakerFSM, int> LoadOrder = new();

    /// <summary>
    /// (0.3.52) The room's originals are on again, each parent before its parts: those not started yet come on once more in
    /// the order the room had them. Grand Mother Silk's finger blades look up whose they are a frame after they start, by
    /// when the hand they are on, now started before them, had left her.
    /// </summary>
    public static void StartInLoadOrder() {
        var held = LoadOrder.Where(pair => pair.Key != null && !pair.Key.Fsm.Started)
            .OrderBy(pair => pair.Value).Select(pair => pair.Key).ToList();
        LoadOrder.Clear();
        // the room switched it off since, with a group of enemies or by itself (a later wave's: Hang_04's pilgrims hide until
        // their wave calls them): played alone, that started it
        foreach (var fsm in held.Where(fsm => !fsm.isActiveAndEnabled && IsHeld(fsm))) StartHidden(fsm);
        // only one now ahead of a part of its own that was ahead of it: it would start after the rest of its enemy too, whose
        // other scripts measure what it sets up (a hanging Blade Spider's body)
        var fsms = held.Where(fsm => fsm.isActiveAndEnabled && !fsm.Fsm.Started).ToList();
        var late = new HashSet<PlayMakerFSM>();
        for (var i = 1; i < fsms.Count; i++) {
            var own = fsms[i].transform;
            if (fsms.Take(i).Any(part => part.transform != own && part.transform.IsChildOf(own) &&
                    (late.Contains(part) || PlayMakerFSM.FsmList.IndexOf(part) > PlayMakerFSM.FsmList.IndexOf(fsms[i])))) {
                late.Add(fsms[i]);
            }
        }

        fsms.RemoveAll(fsm => !late.Contains(fsm));
        foreach (var fsm in fsms) {
            fsm.Fsm.Finished = true;
            fsm.enabled = false;
        }

        foreach (var fsm in fsms) fsm.enabled = true;
    }

    /// <summary>Whether an FSM's start was held.</summary>
    public static bool IsHeld(PlayMakerFSM fsm) => fsm.Fsm is { Started: false, Finished: true };

    /// <summary>
    /// Runs the first states of a hidden original's FSM whose start was held, for a game that follows it: a takeover enters
    /// it in the middle, where it needs the objects those states find or make.
    /// </summary>
    public static void StartHidden(PlayMakerFSM fsm) {
        fsm.Fsm.Finished = false;
        var running = FsmExecutionStack.StackCount;
        try {
            fsm.Fsm.Start();
        } catch (Exception e) {
            // (a crawler told to crawl while it is off) PlayMaker still counts the FSM as running then
            while (FsmExecutionStack.StackCount > running) FsmExecutionStack.PopFsm();
            Logger.Debug($"(coop) {fsm.name}'s {fsm.FsmName} started while hidden up to {fsm.ActiveStateName}: {e.Message}");
        }

        fsm.Fsm.OnDisable();
    }

    /// <summary>Queues a parent change that runs after the hiding, if canRun still holds then.</summary>
    public static void Enqueue(Func<bool> canRun, System.Action run) => Queue.Enqueue(canRun, run);

    /// <summary>Clears all queued callbacks on hook deregistration.</summary>
    public static void Clear() {
        Queue.Clear();
        LoadOrder.Clear();
    }
}
