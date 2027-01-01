using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>The clip a takeover goes on with (<see cref="TakeoverStates.ClipFrom"/>).</summary>
internal enum TakeoverClip { Entered, CopysFrame, CopysEnd }

/// <summary>
/// (coop, 0.3.23) A takeover (Entity.MakeHost) enters each FSM's state from the scene host's game while the original is
/// still hidden (inactive), then switches it on. Two things went wrong in Coral_02 when the host left (takeover_coral):
/// <list type="bullet">
/// <item>The hanging Blade Spider and the Pilgrim 01 Judge Buddy wait in Ambush Ready, which holds them kinematic. The
/// takeover entered that state, then set every body by TakeoverBodies' rule, which made them dynamic (each has a solid
/// collider): both fell through the floor and died below the room. The body is now set before the states are entered,
/// so a state that sets it has the last word, as in the game.</item>
/// <item>The Pilgrim BellThrower's Patrol walks by a coroutine (WalkLeftRight). Started on the inactive original, Unity
/// refused it and logged an error (no exception, so it was not entered again once the original was on), and it stood
/// still. A state whose coroutine was refused is now entered again after the original is switched on, as a state that
/// threw while inactive already was.</item>
/// </list>
/// Unity-free, so it is tested without the game.
/// shortcut: a refusal is read from Unity's log text; if Unity ever words it differently, re-entry stops (takeover_coral
/// fails on a BellThrower standing still).
/// </summary>
internal static class TakeoverStates {
    /// <summary>(0.3.51) How long after a takeover its clip is watched, and how long that is over before the enemy goes on.</summary>
    public const float ClipWatchS = 15f, ClipOverS = 0.2f;

    /// <summary>
    /// (0.3.51) What the taken-over original's animator goes on with. Always the copy's clip at its last frame, a state that
    /// waits for an event of an earlier frame waited for good. Now the clip its state started as it was entered; else
    /// the copy's, from the frame it is at while that still plays.
    /// </summary>
    public static TakeoverClip ClipFrom(bool stateStartedOne, bool loops, bool copyPlays) =>
        stateStartedOne ? TakeoverClip.Entered : !loops && copyPlays ? TakeoverClip.CopysFrame : TakeoverClip.CopysEnd;

    /// <summary>(0.3.55) Whether a state with these steps waits on a clip an earlier state started.</summary>
    public static bool WaitsForEarlierClip(IEnumerable<string> steps) {
        var waits = false;
        foreach (var step in steps) {
            if (step.StartsWith("Tk2dPlay")) return false;
            waits |= step.StartsWith("Tk2dWatchAnimationEvents");
        }

        return waits;
    }

    /// <summary>Whether a log line is Unity refusing a coroutine on an inactive object.</summary>
    public static bool RefusedCoroutine(string message) =>
        message.StartsWith("Coroutine '") && message.Contains("' couldn't be started because ");

    /// <summary>Not inlined: takeover_coral's twin skips it, which gives false (the body set after the states).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SetsBodyFirst() => true;

    /// <summary>Not inlined: takeover_coral's twin skips it, which gives false (a refused state not entered again).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool EntersRefusedAgain() => true;

    /// <summary>
    /// (Silkbound) Whether a takeover replays this start-up state's actions (EntityInitializer.InitializeFsm) before it
    /// enters the scene host's state. Not a resting state (an arena enemy's Dormant, a battle gate's Opened): the enemy
    /// may have left it long ago, and the state entered next is the real one. Replayed, Room_Forge's Dormant hid a Dock
    /// Flyer that was mid-attack when the host left (its renderer off, its hit box on, the replay skips SetCollider):
    /// invisible in both games and still hitting (2026-11-24 play, repro'd live).
    /// </summary>
    public static bool ReplaysAtTakeover(string stateName) => stateName.ToLower() is not ("dormant" or "opened");

    /// <summary>
    /// (Silkbound) Whether a takeover's replay of a start-up state runs this action. Not one that only sets how the enemy
    /// looks (its renderer, its colour or fade): what the players saw is the scene host's, already on the hidden original
    /// (SSMP's renderer components set it there too), and a start-up that hides the enemy until it emerges hid one
    /// already out, in both games, with its hit box on (2026-11-24 play: many enemies, not only Room_Forge's Dock Flyer).
    /// </summary>
    public static bool ReplaysActionAtTakeover(string actionType) => actionType is not
        ("SetMeshRenderer" or "SetSpriteRenderer" or "Tk2dSpriteSetColor" or "Tk2dSpriteTweenColor" or "FadeNestedFadeGroup");

    /// <summary>
    /// (0.3.52) Whether a step sets an enemy going (true) or stops it (false) by its own movement script, which then moves
    /// it through any number of states; null for any other step.
    /// </summary>
    public static bool? SetsGoing(string actionType) => actionType switch {
        "StartCrawler" or "StartWalker" or "StartWalkerV2" or "StartClimber" => true,
        "StopCrawler" or "StopWalker" or "StopWalkerV2" or "StopClimber" => false,
        _ => null
    };

    /// <summary>(0.3.52) Whether a step sets the speed or clips such a script goes by (a Blade Spider's own is 0).</summary>
    public static bool SetsHowItGoes(string actionType) => actionType is "SetCrawlerSpeed" or "SetCrawlerAnim" or "SetWalkerSpeed";

    /// <summary>
    /// (0.3.52) Whether a step gives an enemy its speed, as a rule once as its state is entered: a takeover enters the state
    /// while the enemy is off, and a body that is off keeps no speed (a sucking Ductsucker stayed where it was).
    /// </summary>
    public static bool GivesSpeed(string actionType) => actionType.StartsWith("SetVelocity") || actionType == "FireAtTarget";

    /// <summary>
    /// (0.3.52) The states an enemy went through from its start to the one it is taken over in, that one left out, by the
    /// fewest steps. One only an event from anywhere leads to: those from its start as long as each has one way on.
    /// </summary>
    public static List<string> PathTo(string start, string current, Func<string, IReadOnlyList<string>> next) {
        var from = new Dictionary<string, string?> { [start] = null };
        var open = new Queue<string>(from.Keys);
        while (open.Count > 0 && !from.ContainsKey(current)) {
            var state = open.Dequeue();
            foreach (var to in next(state)) if (from.TryAdd(to, state)) open.Enqueue(to);
        }

        var path = new List<string>();
        if (from.ContainsKey(current)) {
            for (var state = from[current]; state != null; state = from[state]) path.Insert(0, state);
        } else {
            for (var state = start; !path.Contains(state);) {
                path.Add(state);
                if (next(state) is not [var only]) break;
                state = only;
            }
        }

        return path;
    }
}
