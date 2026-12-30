using System.Linq;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.3.53) A talk that pays out and then waits for the money counter to stop (the Salt Manor's fishing collector, Give
/// Fish) never went on when it paid nothing: AddCurrency leaves the counter alone at 0. Alone that cannot happen, he only
/// asks for the fish of a player who has some. Together the friend who read his line longer had none left, handed in by
/// the other meanwhile (the fish are the group's), and their hero stood there for good (Nexus, 2026-12-29).
/// </summary>
internal static class NothingPaid {
    /// <summary>Postfix on <c>RespondToCurrencyCounterEvents.OnEnter</c>: with nothing paid in its state, it answers at once.</summary>
    public static void WaitPostfix(RespondToCurrencyCounterEvents __instance) {
        if (!__instance.State.Actions.OfType<AddCurrency>().Any(a => a.Enabled && a.Amount.Value <= 0 &&
                Equals(a.CurrencyType.Value, __instance.CurrencyType.Value))) return;
        Debug.Log($"[BossRule] {__instance.Fsm.GameObjectName} paid nothing in {__instance.State.Name}: it goes on without the money counter");
        __instance.Fsm.Event(__instance.Response);
    }
}
