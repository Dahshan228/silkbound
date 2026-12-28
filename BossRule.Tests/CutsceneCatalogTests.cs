using System.IO;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

public class CutsceneCatalogTests {
    private static readonly string Shipped = File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "cutscenes.json"));

    [Fact]
    public void The_shipped_catalog_loads_every_cutscene_with_its_room_fsm_and_start() {
        var entries = CutsceneCatalog.Load(Shipped);
        Assert.Equal(40, entries.Count);
        Assert.Equal(entries.Count, entries.Select(e => e.Name).Distinct().Count());
        Assert.All(entries, e => Assert.True(e.Scenes.Count > 0 && e.Object != "" && e.Fsm != "" && e.Start.Count > 0, e.Name));
    }

    // Bay_02's trap shrine is Chapel States/Present/Crest Get Shrine, its entry Present/Crest Get Shrine: an exact path
    // only, and no game followed the DLC's opening (2026-12-17)
    [Fact]
    public void An_entry_path_finds_the_object_under_any_parents_but_not_a_lookalike_name() {
        Assert.True(CutsceneCatalog.PathMatches("Present/Crest Get Shrine", "Present/Crest Get Shrine"));
        Assert.True(CutsceneCatalog.PathMatches("Chapel States/Present/Crest Get Shrine", "Present/Crest Get Shrine"));
        Assert.True(CutsceneCatalog.PathMatches("Boss Scene/Bay Pirate Boss/Crest Get Shrine", "Crest Get Shrine"));
        Assert.False(CutsceneCatalog.PathMatches("Chapel States/Old Present/Crest Get Shrine", "Present/Crest Get Shrine"));
        Assert.False(CutsceneCatalog.PathMatches("Other/Crest Get Shrine", "Present/Crest Get Shrine"));
    }

    [Fact]
    public void An_entry_is_followed_unless_it_says_not() {
        var entries = CutsceneCatalog.Load(
            """[{"name": "a", "scenes": ["R"], "object": "O", "fsm": "F", "start": ["S"]},""" +
            """ {"name": "b", "scenes": ["R"], "object": "O", "fsm": "F", "start": ["S"], "follow": false}]""");
        Assert.Equal(new[] { true, false }, entries.Select(e => e.Follow));
    }

    // Followed are the cutscenes proven in all four cases (bellhart_web is a wake-up, each player's own); each names the
    // state by which a hero nothing else gives back takes input again: the Widow's talk's End (her roar runs only in the
    // game that runs her), a shrine's Set Finished (a follow past its End); none for Greymoor's crash, whose
    // landing in Greymoor_01 gives each game's hero back; the Churchkeeper's End (a follower pressing on first);
    // the Seamstress's Talk End 3 and the Pinstress's Down To Idle, after their videos; a crest's End 2; (0.3.27) a
    // boss room's intro where its boss's start gives the hero back (Lost Lace's Begin Battle, Grand Mother Silk's Silk
    // Enter), none for her death sequences, which end in their ending's scene change
    // a hit on a crest's setter at its first stab ends its interaction (CONVO_END_FORCED) and the FSM goes to Cancel,
    // giving only the setter back: a follower held since the follow's start is given back there
    [Fact]
    public void A_crest_cancelled_by_a_hit_gives_its_follower_back_at_Cancel() {
        Assert.Equal("Cancel", CutsceneCatalog.Load(Shipped).Single(e => e.Name == "crest_reaper").Cancel);
        var bare = CutsceneCatalog.Load(
            """[{"name": "a", "scenes": ["R"], "object": "O", "fsm": "F", "start": ["S"]}]""");
        Assert.Null(bare[0].Cancel);
    }

    [Fact]
    public void A_crest_never_follows_into_its_memory() {
        Assert.Equal(new[] { "To Memory" }, CutsceneCatalog.Load(Shipped).Single(e => e.Name == "crest_reaper").Skip!);
        var bare = CutsceneCatalog.Load(
            """[{"name": "a", "scenes": ["R"], "object": "O", "fsm": "F", "start": ["S"]}]""");
        Assert.Empty(bare[0].Skip!);
    }

    [Fact]
    public void The_followed_cutscenes_name_the_state_by_which_a_held_hero_is_given_back() {
        var entries = CutsceneCatalog.Load(Shipped);
        Assert.Equal(new[] { "lost_lace_intro", "grand_mother_silk_challenge", "karmelita_challenge", "grand_mother_silk_intro", "grand_mother_silk_death",
                "grand_mother_silk_cursed", "churchkeeper_intro", "greymoor_crash", "widow_intro", "shrine_silkspear",
                "shrine_swift_step", "shrine_silk_charge", "shrine_thread_storm", "shrine_cling_grip", "crest_beast",
                "crest_wanderer", "crest_reaper", "crest_seafarer_bay02", "crest_seafarer", "bay_town_assault_outro", "bay_treasure_island_outro", "drifters_cloak", "charge_slash",
                "bellway_ride", "caravan_ride" },
            entries.Where(e => e.Follow).Select(e => e.Name));
        Assert.Equal(new[] { "Begin Battle", null, null, "Silk Enter", null, null, "End", null, "End", "Set Finished", "Set Finished", "Set Finished", "Set Finished",
                "Set Finished", "End 2", "End 2", "End 2", "End 2", "End 2", "End", "Activate Crest Shrine", "Talk End 3", "Down To Idle", null, null },
            entries.Where(e => e.Follow).Select(e => e.Release));
        Assert.Null(CutsceneCatalog.Load("""[{"name": "a", "scenes": ["R"], "object": "O", "fsm": "F", "start": ["S"]}]""")[0].Release);
    }

    // (Silkbound) The Town Assault captain's talk: each game makes its own Jump Away End and End, so a follow never cuts
    // its Jump Away (SUBS DEPART: the subs leaving, the after-battle light) short in the game that followed
    [Fact]
    public void The_town_assault_outro_lets_each_game_finish_its_own_jump_away() {
        var outro = CutsceneCatalog.Load(Shipped).Single(e => e.Name == "bay_town_assault_outro");
        Assert.Equal("Battle Scene/Wave 4/Bay Pirate Boss/Bay Defeat NPC", outro.Object);
        Assert.Equal(new[] { "Bay Outro 1" }, outro.Start);
        Assert.Equal(new[] { "Jump Away End", "End" }, outro.Skip);
    }

    // (0.3.21) A ride is its rider's: the other game shows what the room shows (the Bell Beast coming; the caravan
    // leaving) and keeps its own hero, never following the rider's own states (the map, the fling, the room change)
    [Fact]
    public void A_ride_is_followed_without_the_followers_hero() {
        var entries = CutsceneCatalog.Load(Shipped);
        Assert.Equal(new[] { "bellway_ride", "caravan_ride" }, entries.Where(e => e.KeepsHero).Select(e => e.Name));
        var beast = entries.Single(e => e.Name == "bellway_ride");
        Assert.Equal(new[] { "Appear Delay" }, beast.Start);
        Assert.Subset(beast.Skip!.ToHashSet(), new[] { "Open map", "Fade", "Hero Jump", "Hero Fire", "Jump Sing",
            "Time Passes", "Go To Stag Cutscene" }.ToHashSet());
        Assert.Empty(beast.LeaveAt!);
        Assert.Equal(new[] { "Sound With", "Sound Without" }, entries.Single(e => e.Name == "caravan_ride").LeaveAt);
        var bare = CutsceneCatalog.Load(
            """[{"name": "a", "scenes": ["R"], "object": "O", "fsm": "F", "start": ["S"]}]""");
        Assert.False(bare[0].KeepsHero);
        Assert.Empty(bare[0].LeaveAt!);
    }

    [Fact]
    public void A_rooms_entries_are_those_naming_it() {
        var entries = CutsceneCatalog.Load(Shipped);
        Assert.Equal(new[] { "bellhart_arrival", "bellhart_web" }, CutsceneCatalog.InRoom(entries, "Belltown").Select(e => e.Name));
    }
}
