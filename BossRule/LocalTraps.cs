using System;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.3.20) The room objects a player's own game sets off (its hero stands on, lands on, hits or walks under them) and
/// that change the room's terrain or hurt, and how each is set off in another game. Unity-free, so BossRule.Tests
/// compiles it.
/// </summary>
internal static class LocalTraps {
    /// <summary>The platforms that crumble under a hero or a hit, break and rebuild: one FSM under two names, on the Marrow's
    /// (0.3.21: Bone_03's is a "Control") and, 0.3.46, on every other room's of its make (Mount Fay's, the tall ones).</summary>
    private static readonly (string Fsm, string Name)[] Crumbling = [
        ("bone_crumble_plat", "bone_plat_"), ("Control", "bone_plat_"),
        ("bone_crumble_plat", "crumble_plat_peak_"), ("Control", "crumble_plat_peak_"),
    ];

    /// <summary>(0.3.46) The platforms that sink under a hero and come back up: Bilewater's moss, the Deep Docks' lava.</summary>
    private static readonly (string Fsm, string Name)[] Sinking = [("Control", "moss_crumble_plat"), ("Control", "lava_crumble_plat")];

    private const string Grate = "Start Inspect";

    /// <summary>One that takes the hero along: only a hero standing in its arena.</summary>
    public static bool Carries(string name) => name.StartsWith(Grate, StringComparison.Ordinal);

    /// <summary>How a corpse's name starts: it comes out long after its room did (TrapFollow.EnabledPostfix).</summary>
    public const string LastTalk = "Corpse ";

    /// <summary>Each kind: its FSM's name, how its object's name starts, the state it waits in, and each state its setting
    /// off enters with the event that enters it from the waiting state.</summary>
    public static readonly (string Fsm, string Name, string[] Waits, (string State, string Event)[] Sets)[] Kinds = [
        // a hero lands on it (COLLIDE, its checks) or hits it (DAMAGED): it crumbles, breaks and rebuilds
        .. Crumbling.Select(k => (k.Fsm, k.Name, new[] { "Idle", "Check Collision", "Check Collision 2", "Try H Crumble" },
            new[] { ("Crumble Antic", "CRUMBLE") })),
        .. Sinking.Select(k => (k.Fsm, k.Name, new[] { "Idle" }, new[] { ("Drop Antic", "COLLIDE") })),
        // a hero lands on it (its trigger's LAND) or slashes its chain: it falls and stays down
        ("Control", "Chain Drop Platform", ["Idle"], [("Break Antic", "LAND"), ("Slash Break", "BREAK")]),
        // a floor that collapses under a hero (Bone_01's Battle Scene); its Antic Type passes inside one frame, so a
        // watch sees Idle, then Antic or Antic Metal (0.3.21's probe_collapser)
        ("Control", "Collapser Small", ["Idle"], [("Antic Type", "BREAK"), ("Antic", "BREAK"), ("Antic Metal", "BREAK")]),
        // a boulder a hero's walk or hit drops: it falls and hurts (Impact Damager 2)
        ("Control", "Bone_Boulder", ["Idle", "Shake"], [("Drop Antic", "DROP")]),
        // a wall a hero strikes rumbles and explodes (Bone_07's Explode Sequence)
        ("Control", "explode_wall", ["Idle"], [("Strike", "STRIKE"), ("Set PD", "STRIKE S")]),
        // and the floor over the lava challenge's arena, the way down into it
        ("Control", "explode_floor_battle", ["Idle"], [("Strike", "STRIKE"), ("Set PD", "STRIKE S")]),
        // a deposit each hit wears down until it breaks
        ("Control", "tool_metal_deposit", ["Idle"], [("Hit Register Event", "HIT"), ("Instant Break", "BREAK")]),
        // (0.3.21) a jail door three hits break (Bone_12): its Break lets its Jail Scene's prisoner out. Only the break
        // is told: a hit's Hit Pos Check cancels by the local hero's side, so another game's count could differ
        ("Control", "jail_door", ["Idle", "Hit"], [("Break", "BREAK")]),
        // (0.3.21) Bone_10's Caravan Lech, wounded when its own hero comes back by the Spa Door: its Wounded State puts
        // the Lech away and its Wounded child out. No event leads there from Idle: "@" tells the state, set directly
        ("Dialogue", "Caravan Lech", ["Idle"], [("Wounded State", "@Wounded State")]),
        // Clover's lilypad traps: the lilypad the trap picked (Is Enemy) snaps at a hero who lands on it (Land) or plays
        // the Needolin by it (Drift L/R). Each game runs its own lilypads (under SSMP's copy of the trap in a friend's
        // game), so a friend's snap showed in their game only
        ("Control", "Lilypad Plat", ["Drift L", "Drift R", "Land"], [("Trap Antic 1", "ENEMY")]),
        // (0.3.46) the traps a hero's foot, hit or an enemy springs. Told as a state ("@") where the trap's own event first
        // asks whether it is on this game's screen, or is not taken while it gleams. Whom it catches each game finds itself
        ("Control", "Mite Trap", ["Idle", "Gleam", "Cancel"], [("Antic", "@Antic"), ("Snap Mite", "@Antic"), ("Antic Q", "@Antic")]),
        ("Control", "Swamp Trap Wire", ["Idle"], [("Touch", "TOUCH"), ("Snap", "TOUCH")]),
        ("Control", "Pilgrim Trap Wire", ["Idle"], [("Touch", "@Touch"), ("Snap", "@Snap")]),
        ("Control", "Hunter Trap Plate", ["Idle"], [("Step", "@Step")]),
        ("Control", "Dust Trap Spike Plate", ["Idle"], [("Step", "STEP"), ("Activate Spikes", "STEP"), ("Damager On", "STEP")]),
        ("Control", "Dust Trap Spike Dropper", ["Idle"], [("Fall Antic", "FALL"), ("Fall", "FALL")]),
        // the cage over a trapped bench: it comes down in every game (on whoever is under it), and broken it lets them out.
        // Its catch is heard everywhere ("+"): the hunters come for a caged friend in the game that runs them
        ("Control", "Cage", ["Init", "Idle", "Hit"],
            [("Capture", "ACTIVATE+HORNET CAGED"), ("Miss", "ACTIVATE"), ("Break", "@Break")]),
        // ambushes a hero walks into: the Docks' bombers through the roof, the Whiteward husk, the Grove's barrel
        ("Control", "Dock Bomber Ambush", ["Idle"], [("Explode", "ENTER"), ("Bomber Entry", "ENTER")]),
        ("Control", "Husk Item Ambush", ["Idle", "Ambush Ready"], [("Ambush", "@Ambush"), ("End", "@Ambush")]),
        ("Control", "Barrel Breaker", ["Idle"], [("Antic", "ENTER"), ("Break", "ENTER")]),
        // arenas a player's own act starts, whose room changes with it: the table in Ant_08 the roof falls on, the gong
        // whose hatch the Chef's kitchen drops its cooks through, the dark hall's lamps in Under_18
        // (whose way out opens only for who picks up the nectar after it: told too, or the friend stays shut in)
        ("Control", "BattleStart Inspect Region", ["Idle", "Wait for item get"], [("Crash", "@Crash"), ("Enable Exit", "@Enable Exit")]),
        ("Gong Hit Reaction", "Kitchen Pipe Gong", ["Wait For Hit"], [("Hit Wait", "@Hit Wait")]),
        ("Start Control", "Battle Start Sequence", ["Idle"], [("Start Pause", "OPEN")]),
        // the Steel Servant's rite: whoever hears it out calls the Summoned Saviour for all. The boss is the scene host's to
        // wake, so a friend whose own talk was over stood held until the host had come and heard it too
        ("Control", "Steel Servant Scene", ["Idle", "Capture", "Flourish", "Convo"],
            [("End Dialogue", "@End Dialogue"), ("Summon Start", "@End Dialogue")]),
        // the Slab's grate a hero slams down through into the fight, shut again behind them: with everyone on it (Carries)
        ("Control", Grate, ["Idle"], [("Crouch", "INTERACT")]),
        // fights whose end (the way out, the stage's) comes after the beaten one's last talk, which is one player's (the
        // room's scene host's: SSMP's CorpseStory): heard by them, it ends for all
        ("Death", LastTalk + "Song Knight", ["NPC Idle"], [("Leave Antic", "@Leave Antic")]),
        ("Control", LastTalk + "Garmond BlackThreaded", ["Activate NPC"],
            [("Garmond Collapse", "@Garmond Collapse"), ("End", "+GARMOND DEFEATED")]), // (Zaza comes to him)
        ("Control", LastTalk + "Tormented Trobbio", ["Leave End"], [("Spawn Item", "@Spawn Item")]),
        ("Dialogue", "Bay Smeebug", ["Final NPC Ready"], [("Die", "@Die")]),
        // the bank's chests, which nothing saves (Hang_06_bank): opened by one, open and empty for all
        ("Chest Control", "Chest", ["Idle"], [("Open", "QUICK OPEN")]),
    ];

    /// <summary>(0.3.21) The word a state-told kind ("@") going off in its set state tells the room: the Lech's Wounded
    /// State puts the Lech away in the frame it enters. Null for terrain (a scene unloading takes it off broken).</summary>
    public static string? SeenSet(string fsm, string name, string? now) => Kind(fsm, name) is { } kind
        ? kind.Sets.Where(s => s.State == now && StateOf(s.Event) != null).Select(s => s.Event).FirstOrDefault()
        : null;

    /// <summary>(0.3.21 Task 10 Step 2) A set state that keeps a game static for some room changes, told to every
    /// player (not only the room's) so one who comes in later sees what the doer's game shows: the Lech's Wounded State
    /// sets LECH_WOUNDED for 3 (its SetStaticVariable), which its Wounded? reads first on each entry.</summary>
    private static readonly (string Name, string Event, string Static, int Rooms)[] Lasting =
        [("Caravan Lech", "@Wounded State", "LECH_WOUNDED", 3)];

    /// <summary>TrapFollow's room word's prefix ("Trap:" path "|" event).</summary>
    public const string TrapPrefix = "Trap:";

    /// <summary>The static and its room changes a room word's (path "|" event) set state keeps, or null.</summary>
    public static (string Static, int Rooms)? LastingOf(string word) {
        var bar = word.LastIndexOf('|');
        if (bar < 0) return null;
        var path = word.Substring(0, bar);
        var (name, ev) = (path.Substring(path.LastIndexOf('/') + 1), word.Substring(bar + 1));
        return Lasting.Where(l => name.StartsWith(l.Name, StringComparison.Ordinal) && l.Event == ev)
            .Select(l => ((string, int)?) (l.Static, l.Rooms)).FirstOrDefault();
    }

    /// <summary>Whether the server sends a word to every other player, not only the room's: a room word whose set
    /// state keeps a static (one word: a second sent in the same frame replaced the first, single data).</summary>
    public static bool ToEveryone(string state) => state.StartsWith(TrapPrefix, StringComparison.Ordinal) &&
                                                   LastingOf(state.Substring(TrapPrefix.Length)) != null;

    /// <summary>(0.3.46) A set-off's event for the object itself and the one it calls out to the whole room ("+"), if any.</summary>
    public static (string Event, string? Heard) Split(string ev) =>
        ev.IndexOf('+') is var plus and >= 0 ? (ev.Substring(0, plus), ev.Substring(plus + 1)) : (ev, null);

    /// <summary>(0.3.46) The one of <paramref name="known"/> that is <paramref name="path"/> with more or fewer folders
    /// above it, or null (none, or several).</summary>
    public static string? SamePath(string path, System.Collections.Generic.IEnumerable<string> known) {
        var same = known.Where(k => k == path || k.EndsWith("/" + path, StringComparison.Ordinal) ||
                                    path.EndsWith("/" + k, StringComparison.Ordinal)).ToArray();
        return same.Length == 1 ? same[0] : same.FirstOrDefault(k => k == path);
    }

    /// <summary>(0.3.21) The state a room word names ("@" and the state), set directly; null for an event.</summary>
    public static string? StateOf(string ev) => ev.StartsWith("@", StringComparison.Ordinal) ? ev.Substring(1) : null;

    /// <summary>(0.3.21) A player's hazard respawn sends that game's broken ones back whole at once: each kind's FSM,
    /// how its name starts, its event, the states seen just after a reset (its reset state passes inside one frame),
    /// the states only a reset leaves for those, and every state a reset leaves from.</summary>
    public static readonly (string Fsm, string Name, string Event, string[] Into, string[] Leaves, string[] From)[]
        Resets = [
            .. Crumbling.Select(k => (k.Fsm, k.Name, "HAZARD RESPAWNED", new[] { "Hazard Respawn Reset", "Idle" },
                new[] { "Crumble Antic", "Break", "Core Antic" }, new[] { "Crumble Antic", "Break", "Core Antic", "Rebuild" })),
            .. Sinking.Select(k => (k.Fsm, k.Name, "HAZARD RESPAWNED", new[] { "Hazard Reset", "Idle" },
                new[] { "Drop Antic", "Drop", "Return Antic" }, new[] { "Drop Antic", "Drop", "Return Antic" })),
        ];

    /// <summary>(0.3.21) A crumbling platform's timed states and the state each one's own wait leads to. The game whose
    /// hero set it off tells each step ("@" and the next state); another game's platform waits for it, because a hit's
    /// or a respawn's pause stops the setting-off game's clock (0.17 s each), so its timers ran behind and the other game
    /// played a Core Antic or Rebuild the setting-off game never did (probe_traps fall, 2026-11-10_174448).</summary>
    public static readonly (string Fsm, string Name, (string From, string To)[] Steps)[] Steps = [
        .. Crumbling.Select(k => (k.Fsm, k.Name, new[] { ("Break", "Core Antic"), ("Core Antic", "Rebuild") })),
    ];

    /// <summary>(0.3.21) How long past its own wait another game's platform waits for the step before taking it itself
    /// (the setting-off game left, or its word was lost).</summary>
    public const float StepWaitS = 1.0f;

    /// <summary>(0.3.21) The step word the setting-off game sends as its platform goes from one timed state to the next,
    /// or null.</summary>
    public static string? StepOf(string fsm, string name, string? before, string? now) =>
        StepsOf(fsm, name).Where(s => s.From == before && s.To == now).Select(s => "@" + s.To).FirstOrDefault();

    /// <summary>(0.3.21) The state a step word leads out of, or null for any other word.</summary>
    public static string? StepFrom(string fsm, string name, string ev) =>
        StepsOf(fsm, name).Where(s => "@" + s.To == ev).Select(s => s.From).FirstOrDefault();

    /// <summary>(0.3.21) The state a timed state's own wait leads to, or null if it is not a held one.</summary>
    public static string? NextOf(string fsm, string name, string? state) =>
        StepsOf(fsm, name).Where(s => s.From == state).Select(s => s.To).FirstOrDefault();

    /// <summary>(0.3.21) Whether another game's platform still waits for the step: in it <paramref name="since"/>
    /// seconds, its own wait <paramref name="wait"/>.</summary>
    public static bool HoldsStep(float since, float wait) => since < wait + StepWaitS;

    /// <summary>(0.3.21) Whether this game tells a platform's steps: its own hero set it off, and if another game's
    /// did too (both heroes on it at once, each game's set-off before the other's word), only the room's scene host's
    /// does, so exactly one game tells them and the other follows.</summary>
    public static bool TellsSteps(bool ownSetOff, bool otherSetOff, bool sceneHost) =>
        ownSetOff && (!otherSetOff || sceneHost);

    private static (string From, string To)[] StepsOf(string fsm, string name) => Steps
        .Where(k => k.Fsm == fsm && name.StartsWith(k.Name, StringComparison.Ordinal)).Select(k => k.Steps)
        .FirstOrDefault() ?? [];

    /// <summary>The Skull King's: they drop on his attack, which his fight's own follow sends (StageFollowed).</summary>
    private const string BossBoulders = "Bone_Boulder SK";

    private static (string Fsm, string Name, string[] Waits, (string State, string Event)[] Sets)? Kind(string fsm,
        string name) => name.StartsWith(BossBoulders, StringComparison.Ordinal) ? null : Kinds
        .Where(k => k.Fsm == fsm && name.StartsWith(k.Name, StringComparison.Ordinal))
        .Cast<(string, string, string[], (string, string)[])?>().FirstOrDefault();

    /// <summary>The event this game's own setting off of such an object sends the room (it just entered a set-off state
    /// from another), or null.</summary>
    public static string? Sets(string fsm, string name, string? before, string? now) {
        if (Kind(fsm, name) is not { } kind || before == now) return null;
        if (Reset(fsm, name) is { } reset && before != null && now != null && reset.Leaves.Contains(before) &&
            reset.Into.Contains(now)) return reset.Event;
        if (kind.Sets.Any(s => s.State == before)) return null;
        return kind.Sets.Where(s => s.State == now).Select(s => s.Event).FirstOrDefault();
    }

    /// <summary>Whether another game's word sets off this game's object: only one still waiting.</summary>
    public static bool Echoes(string fsm, string name, string? now, string ev) =>
        now != null && (Resets.Any(r => r.Event == ev)
            ? Reset(fsm, name) is { } reset && reset.Event == ev && reset.From.Contains(now)
            : Kind(fsm, name) is { } kind && kind.Waits.Contains(now));

    private static (string Fsm, string Name, string Event, string[] Into, string[] Leaves, string[] From)? Reset(
        string fsm, string name) => Resets.Where(r => r.Fsm == fsm && name.StartsWith(r.Name, StringComparison.Ordinal))
        .Cast<(string, string, string, string[], string[], string[])?>().FirstOrDefault();
}
