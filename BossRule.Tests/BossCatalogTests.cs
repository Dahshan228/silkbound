using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

public class BossCatalogTests {
    private const string SampleJson = """
        [{"flag": "defeatedMossMother", "scene": "Mosstown_03", "gate": "left1", "boss": "Moss Mother",
          "start": {"kind": "fsm", "object": "Moss Mother", "fsm": "Control", "state": "Idle", "event": "WAKE"},
          "area": {"kind": "trigger", "object": "Wake Trigger"},
          "needs": {"hasNeedolin": true}, "hp": 1000,
          "phases": [{"object": "Moss Mother", "fsm": "Control", "var": "Rage HP", "value": 500}]}]
        """;

    [Fact]
    public void A_start_matches_each_listed_state_and_event_and_no_part_of_one() {
        var start = new BossStart("fsm", "Boss Scene", "Control", "Idle|Wait", "ENTER|EARLY ENTER");
        Assert.True(start.StartsOn("Idle", "ENTER"));
        Assert.True(start.StartsOn("Wait", "EARLY ENTER"));
        Assert.False(start.StartsOn("Idle", "EARLY"));
        Assert.False(start.StartsOn("Id", "ENTER"));
        Assert.False(start.StartsOn("Run", "ENTER"));
        Assert.False(new BossStart("battleScene", "Battle Scene", null, null, null).StartsOn("Idle", "ENTER"));
    }

    [Fact]
    public void A_start_match_allocates_nothing() {
        // StartGate.ArmOnStart asks it for every FSM event until a gate is armed in a boss room
        var start = new BossStart("fsm", "Boss Scene", "Control", "Idle|Wait", "ENTER|EARLY ENTER");
        start.StartsOn("Wait", "EARLY ENTER");
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++) start.StartsOn("Wait", "EARLY ENTER");
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void Catalog_loads_start_and_area() {
        var e = BossCatalog.Load(SampleJson)[0];
        Assert.Equal(("fsm", "Control", "Idle", "WAKE"), (e.Start.Kind, e.Start.Fsm, e.Start.State, e.Start.Event));
        Assert.Equal("trigger", e.Area.Kind);
        Assert.Equal((1000, 500f), (e.Hp, e.Phases[0].Value));
    }

    [Fact]
    public void Catalog_loads_what_the_boss_needs_and_where_it_is() {
        var e = BossCatalog.Load(SampleJson)[0];
        Assert.Equal(("defeatedMossMother", "Mosstown_03", "Moss Mother"), (e.Flag, e.Scene, e.Boss));
        Assert.True(e.Needs["hasNeedolin"]);
        Assert.Equal("Wake Trigger", e.Area.Object);
    }

    // The Dancers' Dancer Control picks their moves in the scene host's game only (Conductors); others have none
    [Fact]
    public void Catalog_loads_a_fights_conductor() {
        var e = BossCatalog.Load(SampleJson.Replace("\"hp\":", "\"conductor\": \"Dancer Control|Control\", \"hp\":"))[0];
        Assert.Equal("Dancer Control|Control", e.Conductor);
        Assert.Null(BossCatalog.Load(SampleJson)[0].Conductor);
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        Assert.Contains(shipped, b => b.Flag == "defeatedCloverDancers" && b.Conductor == "Dancer Control|Control");
        // several split by ';', each "object|fsm": the Wisp Pyre's four brazier arms
        var arms = shipped.Single(b => b.Flag == "defeatedWispPyreEffigy").Conductor!.Split(';');
        Assert.Equal(4, arms.Length);
        Assert.All(arms, a => Assert.EndsWith("|wisp_brazier_arm", a));
    }

    // The Last Judge's refight: her room's own FSM switches Gate L on at her start, the way onward from right1, so the
    // catalog names it for a held fight to shut (round three's walk-past sweep)
    [Fact]
    public void Catalog_loads_what_a_held_fight_shuts_and_from_which_doors() {
        var onward = BossCatalog.Load(SampleJson.Replace("\"hp\":",
            "\"onward\": [{\"object\": \"Boss Scene/Gate L\", \"from\": [\"right1\"]}], \"hp\":"))[0].Onward!;
        Assert.Equal("Boss Scene/Gate L", onward[0].Object);
        Assert.Equal(new[] { "right1" }, onward[0].From);
        Assert.Empty(BossCatalog.Load(SampleJson)[0].Onward!);
    }

    [Fact]
    public void A_phase_can_be_a_fixed_number_in_an_action() {
        var e = BossCatalog.Load("""
            [{"flag": "f", "scene": "S", "gate": "g", "boss": "SG_head", "start": {"kind": "battleScene", "object": "B"},
              "area": {"kind": "room"}, "needs": {}, "hp": 500,
              "phases": [{"object": "SG_head", "fsm": "Phase Control", "state": "HP Check 1", "action": "CompareHP",
                          "field": "integer2", "value": 451}]}]
            """)[0];
        var phase = e.Phases[0];
        Assert.Equal((null, "HP Check 1", "CompareHP", "integer2", 451f),
            (phase.Var, phase.State, phase.Action, phase.Field, phase.Value));
    }

    [Fact]
    public void Room_area_and_battle_scene_start_need_no_fsm() {
        var e = BossCatalog.Load("""
            [{"flag": "f", "scene": "S", "gate": "g", "boss": "B", "start": {"kind": "battleScene", "object": "Battle Scene"},
              "area": {"kind": "room"}, "needs": {}, "hp": 5, "phases": []}]
            """)[0];
        Assert.Equal(("battleScene", "Battle Scene", null), (e.Start.Kind, e.Start.Object, e.Start.Fsm));
        Assert.Equal(("room", null), (e.Area.Kind, e.Area.Object));
        Assert.Empty(e.Phases);
    }

    [Fact]
    public void A_follow_names_the_states_whose_sends_the_others_repeat() {
        var e = BossCatalog.Load(FollowJson(", \"echo\": \"NPCs Start Singing|Needolin End\""))[0];
        Assert.Equal(["NPCs Start Singing", "Needolin End"], e.Follow!.Echo);
    }

    [Fact]
    public void A_follow_without_echo_repeats_nothing() => Assert.Empty(BossCatalog.Load(FollowJson(""))[0].Follow!.Echo);

    [Fact]
    public void An_echo_with_a_next_state_is_sent_only_on_that_move() {
        var follow = new BossFollow("Intro Flare", "In Range", ["NPCs Start Singing>NPCs Singing Wait", "Needolin End"]);
        Assert.Equal("NPCs Start Singing", follow.EchoOn("NPCs Start Singing", "NPCs Singing Wait"));
        // her bells not all rung: the state cancels to Wait For Cancel, and the host's pilgrims stay silent
        Assert.Null(follow.EchoOn("NPCs Start Singing", "Wait For Cancel"));
        Assert.Null(follow.EchoOn("In Range", "NPCs Start Singing"));
        Assert.Equal("Needolin End", follow.EchoOn("Start Gate", "Needolin End"));
        Assert.True(follow.Echoes("NPCs Start Singing"));
        Assert.False(follow.Echoes("NPCs Singing Wait"));
    }

    private static string FollowJson(string echo) =>
        "[{\"flag\": \"f\", \"scene\": \"S\", \"gate\": \"g\", \"boss\": \"B\", " +
        "\"start\": {\"kind\": \"fsm\", \"object\": \"Boss Scene\", \"fsm\": \"Control\", \"state\": \"Out\", \"event\": \"ENTER\"}, " +
        "\"area\": {\"kind\": \"room\"}, \"needs\": {}, \"hp\": 5, \"phases\": [], " +
        $"\"follow\": {{\"state\": \"Intro Flare\", \"from\": \"In Range\"{echo}}}}}]";

    [Fact]
    public void Entry_without_a_start_is_refused() =>
        Assert.Throws<FormatException>(() => BossCatalog.Load("""[{"flag": "f", "scene": "S", "hp": 5}]"""));

    private static BossEntry Room(string flag, string scene, params (string Name, bool Value)[] needs) =>
        new(flag, scene, "left1", "Boss", new BossStart("fsm", "Boss", "Control", "Idle", "GO"), new BossArea("room", null),
            needs.ToDictionary(n => n.Name, n => n.Value), 100, new List<BossPhase>());

    // The three rooms that hold two catalog entries, in the catalog's order
    private static readonly BossEntry[] SharedRooms = {
        Room("defeatedBoneFlyerGiantGolemScene", "Bone_East_08"),
        Room("defeatedSongGolem", "Bone_East_08", ("hasBrolly", true)),
        Room("defeatedTormentedTrobbio", "Library_13", ("blackThreadWorld", true)),
        Room("defeatedTrobbio", "Library_13"),
        Room("skullKingDefeated", "Bone_15"),
        Room("skullKingDefeatedBlackThreaded", "Bone_15", ("blackThreadWorld", true))
    };

    private static Func<string, bool> TrueOnly(params string[] names) => name => names.Contains(name);

    private static string[] Candidates(string scene, Func<string, bool> playerData) =>
        BossCatalog.Candidates(SharedRooms, scene, playerData).Select(e => e.Flag).ToArray();

    [Fact]
    public void Before_the_black_thread_the_Trobbio_room_holds_Trobbio() =>
        Assert.Equal(new[] { "defeatedTrobbio" }, Candidates("Library_13", TrueOnly()));

    [Fact]
    public void A_variant_whose_needs_hold_comes_before_the_plain_fight() {
        Assert.Equal(new[] { "defeatedTormentedTrobbio", "defeatedTrobbio" }, Candidates("Library_13", TrueOnly("blackThreadWorld")));
        Assert.Equal(new[] { "skullKingDefeatedBlackThreaded", "skullKingDefeated" }, Candidates("Bone_15", TrueOnly("blackThreadWorld")));
    }

    [Fact]
    public void The_Song_Golem_comes_first_and_the_rematch_is_still_a_candidate() =>
        Assert.Equal(new[] { "defeatedSongGolem", "defeatedBoneFlyerGiantGolemScene" }, Candidates("Bone_East_08", TrueOnly("hasBrolly")));

    [Fact]
    public void A_beaten_boss_is_no_candidate() =>
        Assert.Equal(new[] { "skullKingDefeated" },
            Candidates("Bone_15", TrueOnly("blackThreadWorld", "skullKingDefeatedBlackThreaded")));

    // The Dock Foremen: two bodies, and the room gives each its own health (the game's own value can differ: the Clover
    // Dancers' room sets 580 where the game's starting value is 300)
    [Fact]
    public void Each_body_scales_from_the_health_its_room_gives_it() {
        var e = BossCatalog.Load("""
            [{"flag": "defeatedDockForemen", "scene": "Dock_09", "gate": "left1", "boss": "Dock Guard Slasher|Dock Guard Thrower",
              "start": {"kind": "fsm", "object": "Boss Scene", "fsm": "Control", "state": "Battle Ready", "event": "ENTER"},
              "area": {"kind": "room"}, "needs": {}, "hp": 720, "bodyHp": {"Dock Guard Thrower": 520}, "phases": []}]
            """)[0];
        Assert.Equal((720, 520), (e.BaseHp("Dock Guard Slasher"), e.BaseHp("Dock Guard Thrower")));
    }

    // The Last Judge's first fight: her intro (the Needolin, the bell locks, her leap) runs in the scene host's game
    // only, so the other games' arenas, still In Range, follow it to Intro Flare
    [Fact]
    public void An_arena_with_a_long_intro_names_where_the_others_follow_it() {
        var e = BossCatalog.Load("""
            [{"flag": "defeatedLastJudge", "scene": "Coral_Judge_Arena", "gate": "right1", "boss": "Last Judge",
              "start": {"kind": "fsm", "object": "Boss Scene", "fsm": "Control", "state": "Out of Range|Encountered", "event": "ENTER"},
              "area": {"kind": "trigger", "object": "Needolin Range|Refight Range"}, "needs": {}, "hp": 720, "phases": [],
              "follow": {"state": "Intro Flare", "from": "In Range"}}]
            """)[0];
        Assert.NotNull(e.Follow);
        Assert.Equal(("Intro Flare", "In Range"), (e.Follow!.State, e.Follow.From));
        Assert.Null(BossCatalog.Load(SampleJson)[0].Follow);
    }

    // The Widow's room ends on its Boss Scene's own state, which only the game whose player rang her shrine reaches: a
    // game still waiting before it goes there too
    [Fact]
    public void A_room_that_ends_on_its_own_state_names_it_and_the_states_before_it() {
        var e = BossCatalog.Load("""
            [{"flag": "spinnerDefeated", "scene": "Belltown_Shrine", "gate": "right1", "boss": "Spinner Boss",
              "start": {"kind": "fsm", "object": "Spinner Boss", "fsm": "Control", "state": "Dormant", "event": "BATTLE START"},
              "area": {"kind": "room"}, "needs": {}, "hp": 360, "phases": [],
              "end": {"object": "Boss Scene", "fsm": "Control", "state": "Set Sequence Completed", "from": "Speak Ready|Defeated"}}]
            """)[0];
        Assert.Equal(("Boss Scene", "Control", "Set Sequence Completed"), (e.End!.Object, e.End.Fsm, e.End.State));
        Assert.Equal(["Speak Ready", "Defeated"], e.End.From);
        Assert.Null(BossCatalog.Load(SampleJson)[0].End);
    }

    // The Widow's talk takes the talker's hero and only her own roar gives it back, which runs in the scene host's game
    // only: a game that does not run her gives its hero back once her fight starts there
    [Fact]
    public void A_boss_whose_start_leaves_the_hero_held_says_so() {
        var e = BossCatalog.Load("""
            [{"flag": "spinnerDefeated", "scene": "Belltown_Shrine", "gate": "right1", "boss": "Spinner Boss",
              "start": {"kind": "fsm", "object": "Spinner Boss", "fsm": "Control", "state": "Dormant", "event": "BATTLE START"},
              "area": {"kind": "room"}, "needs": {}, "hp": 360, "phases": [], "release": true}]
            """)[0];
        Assert.True(e.Release);
        Assert.False(BossCatalog.Load(SampleJson)[0].Release);
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        Assert.Equal(["spinnerDefeated", "defeatedFirstWeaver"], shipped.Where(b => b.Release).Select(b => b.Flag));
    }

    // (coop) Lost Lace, Abyss Mass, the Bell Eater and Grand Mother Silk set no save flag when beaten: each is won at an
    // end state of its FSM, and its flag is only a name no save has (so it is never read as beaten)
    [Fact]
    public void A_boss_with_no_save_flag_is_won_at_an_end_state() {
        var e = BossCatalog.Load("""
            [{"flag": "silkbound:abyssMass", "scene": "Bone_Steel_Servant", "gate": "left1", "boss": "Abyss Mass",
              "start": {"kind": "fsm", "object": "Abyss Mass", "fsm": "Control", "state": "Dormant", "event": "WAKE"},
              "area": {"kind": "room"}, "needs": {}, "hp": 500, "phases": [],
              "won": {"object": "Abyss Mass", "fsm": "Control", "state": "Death|Gone"}}]
            """)[0];
        Assert.Equal(("Abyss Mass", "Control"), (e.Won!.Object, e.Won.Fsm));
        Assert.Equal(["Death", "Gone"], e.Won.States);
        Assert.Null(BossCatalog.Load(SampleJson)[0].Won);
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        Assert.Equal(["silkbound:lostLace", "silkbound:songKnightSecond", "silkbound:abyssMass", "silkbound:bellEater", "silkbound:grandMotherSilk", "silkbound:blueWhale", "silkbound:bayPirateBossFinal"],
            shipped.Where(b => b.Won != null).Select(b => b.Flag));
        Assert.DoesNotContain(shipped, b => b.Won == null && b.Flag.StartsWith("silkbound:"));
    }

    [Theory] // the room's far door, and the middle of the arena (0.3.53: the last three named an object without a collider: the whole room)
    [InlineData("spinnerDefeated", 95, 9, 50, 8)]
    [InlineData("defeatedBellBeast", 200, 9, 86, 4)]
    [InlineData("defeatedLace1", 35, 4, 97, 8)]
    [InlineData("defeatedAntTrapper", 164, 108, 172, 9)]
    [InlineData("defeatedPhantom", 41, 71, 77, 104)]
    [InlineData("defeatedCloverDancers", 2, 27, 80, 38)]
    [InlineData("defeatedLaceTower", 82, 101, 59, 101)]
    [InlineData("defeatedFirstWeaver", 18, 10, 39, 9)]
    [InlineData("defeatedCoralKing", 55, 30, 55, 551)]
    [InlineData("defeatedCrowCourt", 60, 71.6, 33, 21.6)]
    [InlineData("defeatedKelpPirateCrew", 5, 8, 176, 52)]
    [InlineData("silkbound:bellEater", 69, 8, 146, 8)]
    public void A_boss_whose_gates_shut_inside_its_room_waits_between_them(string flag, float doorX, float doorY, float x, float y) {
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        var box = shipped.First(b => b.Flag == flag).Area.Box!.Value;
        Assert.False(box.Holds(doorX, doorY));
        Assert.True(box.Holds(x, y));
    }

    [Fact]
    public void Skull_Tyrant_waits_for_the_party_in_the_room_on_a_native_wake() {
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        var encounters = shipped.Where(b => b.Scene == "Bone_15" && b.Boss == "Skull King").ToList();
        Assert.Equal(2, encounters.Count);
        Assert.All(encounters, boss => {
            Assert.Equal("room", boss.Area.Kind);
            Assert.True(boss.Start.StartsOn("In Roof", "WAKE"));
        });
    }

    [Fact]
    public void Savage_Beastfly_leaves_the_entrance_open_until_the_native_start() {
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        var boss = shipped.Single(b => b.Scene == "Ant_19");
        Assert.Empty(Onward.Shut(boss.Onward ?? [], "left1"));
        Assert.True(boss.Start.StartsOn("Idle", "ENTER"));
        Assert.True(boss.Start.StartsOn("Idle", "EARLY ENTER"));
    }

    [Fact]
    public void The_Ant_Trappers_arena_follows_the_scene_hosts_into_Enter_Pause() {
        // (coop) on a first meeting the other games' arenas waited in Idle for their own hero under the lid it removes,
        // so their Unencountered Floor stayed (bosses Task 19, NOTES 327)
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        var follow = shipped.Single(b => b.Flag == "defeatedAntTrapper").Follow;
        Assert.NotNull(follow);
        Assert.Equal("Enter Pause", follow!.State);
        Assert.Equal(["Idle", "Wait For Bench Break", "Idle 2"], follow.From.Split('|'));
    }

    // (0.3.46) a hold on the boss's own BATTLE START came after her room had shut its gates or thrown her down (the First
    // Weaver fell out of the world while the fight waited): the room's first step is the one held, a refight's too
    [Theory]
    [InlineData("defeatedFirstWeaver", false, "Shrine First Weaver", "INTERACT")]
    [InlineData("defeatedCloverDancers", false, "Green Prince Boss NPC", "ENTERED")]
    [InlineData("defeatedCoralKing", false, "Boss Scene", "ENTER")]
    [InlineData("defeatedCrowCourt", false, "Battle Start", "ENTER")]
    [InlineData("defeatedAntTrapper", false, "Boss Scene", "ENTER")]
    [InlineData("defeatedBellBeast", false, "Thick Silk Vines Beast", "DESTROY")]
    [InlineData("defeatedBellBeast", true, "Return Battle", "ENTER")]
    public void A_boss_is_held_at_its_rooms_first_step(string flag, bool met, string step, string start) {
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        var scene = shipped.First(b => b.Flag == flag).Scene;
        var held = BossCatalog.Candidates(shipped, scene, name => met && name.StartsWith("encountered")).First(b => b.Flag == flag);
        Assert.Equal((step, start), (held.Start.Object, held.Start.Event));
    }

    [Fact]
    public void The_Phantoms_room_ends_for_a_player_whose_Boss_Scene_never_started() {
        // (coop) a friend who quits during her fight and joins again loads Organ_01 with its Boss Scene in Init (her
        // fight's start is long past) and Battle Gate (1) in Double Close from the load; the host's win reached End,
        // whose BG OPEN opened both gates, but the friend's never left Init, so Battle Gate (1) stayed shut there
        // (0.3.23 world Task 16, K4: phgates-p4)
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        var end = shipped.Single(b => b.Flag == "defeatedPhantom").End;
        Assert.NotNull(end);
        Assert.Equal(("Boss Scene", "Control", "End"), (end!.Object, end.Fsm, end.State));
        Assert.Equal(["Init"], end.From);
    }

    // (0.3.54) her intro is her start: held later, at her own first step, it had already played to the first one in, and
    // held the friend who landed after them while she fought (Nexus, 2026-12-30)
    [Fact]
    public void Lost_Laces_intro_itself_is_held_the_first_and_the_later_one() {
        var lace = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json"))).Single(b => b.Flag == "silkbound:lostLace");
        Assert.Equal("Boss Control/Intro Control", lace.Start.Object);
        Assert.True(lace.Start.StartsOn("Idle", "ENTER"));
        Assert.True(lace.Start.StartsOn("Encountered", "HORNET ENTERED"));
        var intro = CutsceneCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "cutscenes.json"))).Single(c => c.Name == "lost_lace_intro");
        Assert.True(intro.Intro);
        Assert.Equal(["Scene Setup", "Lace Re-emerge"], intro.Start);
    }
}
