using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using HutongGames.PlayMaker;
using SSMP.Api.Client;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRule;

/// <summary>
/// (0.3.46) An ordinary wave arena waits for every connected player, as the bosses do (StartGate; the host's wait rule
/// turns both off): its start shuts its gates, and a friend still on the way stood outside the fight. Each game holds its
/// own start until everyone is between the gates. One the room already fights in (ArenaWaves) holds nobody back.
/// </summary>
internal static class ArenaHold {
    /// <summary>Starts an arena's own story gives, held at the step before it first shuts a way in or takes the hero:
    /// the room, the object, its FSM, and each "state:event" that goes on to the fight.</summary>
    private static readonly (string Scene, string Object, string Fsm, string[] Starts)[] Scripted = [
        ("Ant_08", "BattleStart Inspect Region", "Control", ["Idle:INTERACT"]),
        ("Bay_Fort_12", "Bay Smeebug", "Dialogue", ["Left:FINISHED"]),
        ("Bay_Fort_12", "Bay Smeebug (Working)", "Dialogue", ["Left:FINISHED"]),
        ("Bay_Island_Test", "Inspect Region Battle Start", "Control", ["Idle:INTERACT", "Refight Ready:ENTER"]),
        ("Bay_Raft", "Inspect Region", "Control", ["Idle:INTERACT", "Refight Ready:ENTER"]),
        ("Bay_Ship_06", "Start Control", "Control", ["Idle:ENTER", "Range Check:START"]),
        ("Bone_18", "Pilgrim Stomper Fight NPC", "Dialogue", ["Fight Pause:FINISHED", "Refight Ready:START", "Check Arena:START"]),
        ("Bone_Steel_Servant", "Steel Servant Scene", "Control", ["Idle:ENTER"]),
        ("Cog_10_Destroyed", "Wake Scene", "Control", ["Idle:ENTER"]),
        ("Hang_04", "Start Range", "Control", ["Idle:ENTER"]),
        ("Slab_16", "Start Inspect", "Control", ["Idle:INTERACT"]),
        ("Song_04", "Wake Scene", "Control", ["Idle:ENTER"]),
        ("Under_18", "Battle Start Sequence", "Start Control", ["Idle:OPEN"]),
        ("Ward_09", "Sherma Rescue NPC", "Conversation Control", ["End Dialogue:FINISHED"])
    ];

    /// <summary>SSMP's client manager while connected to a session; set by the client add-on.</summary>
    public static IClientManager? Client;

    /// <summary>Tells the players who the arena waits for ("" once nobody); set by the client add-on.</summary>
    public static Action<string, string>? SendStatus;

    private static readonly HashSet<BattleScene> Battles = [];
    private static readonly Dictionary<PlayMakerFSM, string> Events = new();
    private static string? _room;
    private static (string Scene, string Object, string Fsm, string[] Starts)[] _rows = [];
    private static string _message = "";
    private static bool _letGo;

    /// <summary>(0.3.49) Where this hero has been in the room, and the held arenas whose gates ahead of it are shut.</summary>
    private static readonly List<(float X, float Y)> Path = [];
    private static readonly HashSet<BattleScene> ShutAhead = [];

    private static readonly AccessTools.FieldRef<BattleScene, List<PlayMakerFSM>> GateFsms =
        AccessTools.FieldRefAccess<BattleScene, List<PlayMakerFSM>>("gateFsms");

    /// <summary>Whether a start waits in this game: the hero leaves only by the way it came (StartGate's exits).</summary>
    public static bool Holding => Battles.Count + Events.Count > 0;

    private static bool WaitRuleOn => Client is { } client && client.ServerSettings.BossWaitRule;

    public static void ResetVisit(string? room) {
        if (_message != "" && _room != null) SendStatus?.Invoke(_room, "");
        (_room, _message) = (room, "");
        _rows = room == null ? [] : Scripted.Where(r => r.Scene == room).ToArray();
        Battles.Clear();
        Events.Clear();
        Path.Clear();
        ShutAhead.Clear();
    }

    /// <summary>Whether an ordinary arena may start now; one that may not is kept and starts once everyone is in.</summary>
    public static bool MayStart(BattleScene battle) {
        if (!WaitRuleOn || Look(battle, HeroIn(battle, null)).Allowed) return true;
        if (Battles.Add(battle)) Debug.Log($"[BossRule] Holding the arena {battle.name} until everyone is in");
        return false;
    }

    /// <summary>An arena the room already fights in, or one that is over, waits for nobody.</summary>
    public static void Forget(BattleScene battle) => Battles.Remove(battle);

    /// <summary>Prefix on <c>Fsm.ProcessEvent</c>: a scripted start's step waits here until everyone is in.</summary>
    public static bool ProcessEventPrefix(Fsm __instance, FsmEvent fsmEvent) {
        if (_rows.Length == 0 || _letGo || fsmEvent == null) return true;
        foreach (var row in _rows) {
            if (__instance.Name != row.Fsm || !row.Starts.Contains(__instance.ActiveStateName + ":" + fsmEvent.Name) ||
                __instance.Owner is not PlayMakerFSM owner || owner.gameObject.name != row.Object) continue;
            var battle = Arena();
            // the game's alert ranges see a friend's hero too: the start is this hero's only once they are there
            var heroIn = HeroIn(battle, owner);
            if (battle != null && ArenaWaves.RunsInRoom(battle) || (WaitRuleOn ? Look(battle, heroIn).Allowed : heroIn)) return true;
            if (!Events.ContainsKey(owner)) {
                Debug.Log($"[BossRule] Holding {fsmEvent.Name} in {__instance.ActiveStateName} of {row.Object} until everyone is in");
                StartGate.Release("the arena's start waits for the players not in yet");
            }

            Events[owner] = fsmEvent.Name;
            return false;
        }

        return true;
    }

    /// <summary>Once per frame: a held start goes once everyone is in, and who is missing is told when that changes.</summary>
    public static void Tick() {
        if (GameManager.SilentInstance?.sceneName is { } room && room != _room) ResetVisit(room);
        if (Client != null) Follow();
        if (!Holding || Client == null) return;
        // won in another game while it waited here: no end runs in this one to open what the wait shut
        foreach (var won in Battles.Where(b => b != null && StartGate.BattleCompleted(b) && ShutAhead.Contains(b) && b.openGatesOnEnd)) {
            won.SendEventToChildren("BG OPEN");
        }

        Battles.RemoveWhere(b => b == null || StartGate.BattleStarted(b) || StartGate.BattleCompleted(b));
        foreach (var gone in Events.Keys.Where(f => f == null).ToArray()) Events.Remove(gone);

        WaitResult? waits = null;
        foreach (var battle in Battles.ToArray()) {
            if (ArenaWaves.RunsInRoom(battle)) Battles.Remove(battle); // its follower's start is ArenaWaves'
            else if (Look(battle, HeroIn(battle, null)) is { Allowed: false } look && (WaitRuleOn || !HeroIn(battle, null))) waits = look;
            else {
                Battles.Remove(battle);
                battle.StartBattle();
            }
        }

        foreach (var held in Events.ToArray()) {
            var battle = Arena();
            if (Look(battle, HeroIn(battle, held.Key)) is { Allowed: false } look && !(battle != null && ArenaWaves.RunsInRoom(battle)) &&
                (WaitRuleOn || !HeroIn(battle, held.Key))) {
                waits = look;
                continue;
            }

            Events.Remove(held.Key);
            Debug.Log($"[BossRule] Letting {held.Value} go to {held.Key.name} in {held.Key.ActiveStateName}");
            _letGo = true;
            try {
                held.Key.SendEvent(held.Value);
            } finally {
                _letGo = false;
            }
        }

        if (waits != null && WaitRuleOn) {
            foreach (var battle in Battles) ShutsAhead(battle);
            if (Events.Count > 0 && Arena() is { } scripted) ShutsAhead(scripted);
        }

        var message = waits == null ? "" : WaitRule.Message(waits);
        if (message == _message) return;
        _message = message;
        SendStatus?.Invoke(_room!, message);
    }

    /// <summary>Keeps this hero's path through the room (Onward.Ahead reads its way in from it).</summary>
    private static void Follow() {
        if (HeroController.SilentInstance is not { isHeroInPosition: true } hero) return;
        var at = hero.transform.position;
        if (Path.Count > 0 && Math.Abs(Path[^1].X - at.x) < 1f && Math.Abs(Path[^1].Y - at.y) < 1f) return;
        if (Path.Count >= 4000) Path.RemoveRange(0, 2000);
        Path.Add((at.x, at.y));
    }

    /// <summary>
    /// (0.3.49) A held arena shuts its gates ahead of this hero, as a held boss does (StartGate.ShutsOnward): they shut
    /// only with the start, so whoever waited in Room_Forge could walk on through without the fight. The way in stays
    /// open, and the start shuts it as usual. Only once this hero is in: a friend's copy sets some starts off too.
    /// </summary>
    private static void ShutsAhead(BattleScene battle) {
        if (ShutAhead.Contains(battle) || !HeroIn(battle, null)) return;
        ShutAhead.Add(battle);
        var gates = GateFsms(battle).Where(g => g != null && g.gameObject.activeInHierarchy).ToList();
        var ahead = Onward.Ahead(gates.Select(g => (g.transform.position.x, g.transform.position.y)).ToList(), Path);
        foreach (var i in ahead) gates[i].SendEvent("BG CLOSE");
        Debug.Log($"[BossRule] The arena {battle.name} waits with its gates ahead shut: " +
                  $"{(ahead.Count == 0 ? "none" : string.Join(", ", ahead.Select(i => gates[i].name)))} of {gates.Count}");
    }

    private static BattleScene? Arena() =>
        Object.FindObjectsByType<BattleScene>(FindObjectsSortMode.None).FirstOrDefault(b => b.isActiveAndEnabled);

    /// <summary>Whether this hero stands in the room's arena.</summary>
    public static bool HeroInArena() => Arena() is { } battle && HeroController.SilentInstance is { } hero &&
                                        Contains(battle, hero.transform.position);

    /// <summary>Whether this hero, who set the start off, is still there: one who walked back out would be shut out.
    /// By a scripted start's object too, which can stand outside its arena's area.</summary>
    private static bool HeroIn(BattleScene? battle, PlayMakerFSM? start) =>
        HeroController.SilentInstance is { } hero && (battle == null || Contains(battle, hero.transform.position) ||
            start != null && Vector2.Distance(start.transform.position, hero.transform.position) < 12f);

    /// <summary>Who is in: this hero and every friend inside the arena.</summary>
    private static WaitResult Look(BattleScene? battle, bool heroIn) {
        var inside = battle == null ? null : Inside(battle);
        return WaitRule.Evaluate(Client!.Players.Select(p => new PlayerPresence(p.Id, p.Username, true, p.IsInLocalScene &&
                (inside == null || p.PlayerObject != null && Holds(inside.Value, p.PlayerObject.transform.position))))
            .Append(new PlayerPresence(Presence.LocalId, Client.Username, true, heroIn)).ToList());
    }

    /// <summary>Whether a place is inside an arena; one that names no area is its whole room.</summary>
    public static bool Contains(BattleScene battle, Vector3 at) => Inside(battle) is not { } inside || Holds(inside, at);

    private static bool Holds(ArenaBox inside, Vector3 at) => inside.Holds(at.x, at.y);

    private static ArenaBox? Inside(BattleScene battle) {
        ArenaBox Box(Collider2D c) {
            var b = Presence.ArenaBounds(c);
            return new ArenaBox(b.min.x, b.max.x, b.min.y, b.max.y);
        }

        var trigger = battle.GetComponents<Collider2D>().Where(c => c.enabled && c.isTrigger).Select(Box).ToArray();
        var locks = battle.camLocks == null ? [] : battle.camLocks.GetComponentsInChildren<Collider2D>(true).Select(Box).ToArray();
        if (trigger.Length + locks.Length == 0) { // any of its gates by any name: Bone_Steel_Servant's is a door
            return ArenaBox.Beside(battle.GetComponentsInChildren<HealthManager>(true).Select(h => h.transform.position.x).ToArray(),
                battle.gates == null ? [] : battle.gates.transform.Cast<Transform>().Select(g => g.position.x).ToArray());
        }

        var gates = battle.gates == null
            ? []
            : battle.gates.transform.Cast<Transform>().Where(g => g.name.IndexOf("gate", StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(g => g.position.x).ToArray();
        return ArenaBox.Inside(trigger, locks, gates);
    }
}
