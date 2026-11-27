using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (Silkbound 0.3.27) A copy's corpse that is a boss's whole death (Tormented Trobbio's, kept: Entity.KeptCorpses) plays
/// that death in every game, but its story only in the scene host's, where the fight was won: its talk, its quest's end
/// and the pause it switches off for them. Run whole in the friend's game, Trobbio's corpse took the friend's hero for his
/// defeat talk and then waited for a quest end that comes in the scene host's game only, and the friend never got control
/// back. So the friend's corpse goes into no story state (one that runs a talk, ends a quest or switches pausing off).
/// </summary>
internal static class CorpseStory {
    /// <summary>The corpses whose death plays everywhere and whose story stays with the scene host's game.</summary>
    private static readonly HashSet<string> DeathOnly = ["Corpse Tormented Trobbio"];

    /// <summary>After a copy's corpse came out: its FSMs' ways into a story state taken away.</summary>
    public static void Cut(GameObject corpse) {
        if (!DeathOnly.Contains(corpse.name.Replace("(Clone)", "").Trim())) return;
        foreach (var fsm in corpse.GetComponents<PlayMakerFSM>()) {
            var story = fsm.Fsm.States.Where(IsStory).Select(s => s.Name).ToHashSet();
            if (story.Count == 0) continue;
            foreach (var state in fsm.Fsm.States) {
                state.Transitions = state.Transitions.Where(t => !story.Contains(t.ToState)).ToArray();
            }

            fsm.Fsm.GlobalTransitions = fsm.Fsm.GlobalTransitions.Where(t => !story.Contains(t.ToState)).ToArray();
            Logger.Info($"(coop) {corpse.name}/{fsm.FsmName}: its story ({string.Join(", ", story)}) is the scene host's");
        }
    }

    private static bool IsStory(FsmState state) => state.Actions.Any(a =>
        a.GetType().Name is "RunDialogue" or "EndQuest" ||
        a.GetType().Name == "SetPlayerDataBool" && a.GetType().GetField("boolName")?.GetValue(a) is FsmString {
            Value: "disablePause"
        });
}
