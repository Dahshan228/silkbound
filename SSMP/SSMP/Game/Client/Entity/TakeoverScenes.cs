using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (Silkbound) A talk or shrine that is a part of an enemy (the captain's crest shrine, a child of his body) runs on the
/// copy in a following game. A takeover (<see cref="Entity.MakeHost"/>) hides the copy and shows the original, whose part
/// nobody touched: the host closed the crest's message first, their room loaded again, and the friend's scene was gone
/// with their hero still held in it for good. While this game's hero is held, such a part goes on: it moves over to the
/// original, in the place of its own.
/// </summary>
internal static class TakeoverScenes {
    /// <summary>Before the copy is hidden: its parts in the middle of a scene, out of it (an object that stays switched on
    /// keeps its FSM's state), each with the original's own part.</summary>
    public static List<(Transform Part, Transform Own)> TakeOut(GameObject copy, GameObject original, ICollection<PlayMakerFSM> synced) {
        var taken = new List<(Transform, Transform)>();
        if (HeroController.SilentInstance is not { controlReqlinquished: true } || !copy.activeInHierarchy) return taken;
        foreach (var part in copy.transform.Cast<Transform>().Where(part => InScene(part, synced)).ToList()) {
            if (original.transform.Find(part.name) is not { } own) continue;
            part.SetParent(null, true);
            taken.Add((part, own));
        }

        return taken;
    }

    /// <summary>Once the original is shown.</summary>
    public static void PutIn(List<(Transform Part, Transform Own)> taken) {
        foreach (var (part, own) in taken) {
            own.gameObject.SetActive(false);
            part.SetParent(own.parent, true);
            Logger.Info($"(coop) takeover: {own.parent.name}/{part.name} goes on with this game's hero in it");
        }
    }

    /// <summary>One a player starts by talking to it or touching it, past the state that waits for that.</summary>
    private static bool InScene(Transform part, ICollection<PlayMakerFSM> synced) =>
        part.gameObject.activeSelf && part.GetComponents<PlayMakerFSM>().Any(fsm =>
            !synced.Contains(fsm) && !string.IsNullOrEmpty(fsm.ActiveStateName) &&
            fsm.FsmStates.Any(s => s.Transitions.Any(t => t.EventName == "INTERACT")) &&
            !fsm.FsmStates.Any(s => s.Name == fsm.ActiveStateName && s.Transitions.Any(t => t.EventName == "INTERACT")));
}
