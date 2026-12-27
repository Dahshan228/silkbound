using BossRule;
using Xunit;

namespace BossRule.Tests;

// (Silkbound 0.3.24, shared economy) each coin of a fling is one coin for everyone: whoever takes it first pays the
// shared wallet, and it goes from every other game
public class CoinLedgerTests {
    private sealed class Coin;

    private const string Room = "Bone_04";
    private const string Kill = "kill:7/0";

    [Fact]
    public void A_coin_taken_twice_pays_once() {
        var ledger = new CoinLedger<Coin>();
        ledger.Spawned(Room, Kill, 3, new Coin());
        Assert.True(ledger.TakeLocal(Room, Kill, 3));
        Assert.False(ledger.TakeLocal(Room, Kill, 3));
    }

    [Fact]
    public void A_removed_coin_cannot_be_taken() {
        var ledger = new CoinLedger<Coin>();
        var coin = new Coin();
        ledger.Spawned(Room, Kill, 3, coin);
        Assert.Same(coin, ledger.TakeRemote(Room, Room, Kill, 3));
        Assert.False(ledger.TakeLocal(Room, Kill, 3));
        Assert.Null(ledger.TakeRemote(Room, Room, Kill, 3));
    }

    // the other game's corpse landed first and its player took the coin before this game flung it
    [Fact]
    public void A_coin_taken_before_it_spawns_here_goes_at_once() {
        var ledger = new CoinLedger<Coin>();
        Assert.Null(ledger.TakeRemote(Room, Room, Kill, 0));
        Assert.False(ledger.Spawned(Room, Kill, 0, new Coin()));
        Assert.True(ledger.Spawned(Room, Kill, 1, new Coin()));
    }

    // coins come from a pool: one flung again must not go with a late take of what it was before
    [Fact]
    public void A_reused_coin_is_not_removed_by_its_old_take() {
        var ledger = new CoinLedger<Coin>();
        var coin = new Coin();
        ledger.Spawned(Room, Kill, 0, coin);
        ledger.Spawned(Room, "kill:8/0", 0, coin);
        Assert.Null(ledger.TakeRemote(Room, Room, Kill, 0));
        Assert.Same(coin, ledger.TakeRemote(Room, Room, "kill:8/0", 0));
    }

    // a touched coin's take is sent as its source and number; a coin not shared has none
    [Fact]
    public void A_coin_is_known_by_its_source_and_number() {
        var ledger = new CoinLedger<Coin>();
        var coin = new Coin();
        ledger.Spawned(Room, Kill, 3, coin);
        Assert.Equal((Kill, 3), ledger.Of(coin));
        ledger.Forget(coin);
        Assert.Null(ledger.Of(coin));
    }

    // a pooled coin that went away and came back from an unnumbered fling (its own game's only) is not a shared coin
    [Fact]
    public void A_forgotten_coin_is_not_removed_by_its_old_take() {
        var ledger = new CoinLedger<Coin>();
        var coin = new Coin();
        ledger.Spawned(Room, Kill, 0, coin);
        ledger.Forget(coin);
        Assert.Null(ledger.TakeRemote(Room, Room, Kill, 0));
    }

    // an object's flings count again from the start on each visit; a kill's id is never used again
    [Fact]
    public void Another_rooms_takes_are_dropped_on_clear() {
        var ledger = new CoinLedger<Coin>();
        const string pot = "Bone_04:Pot#1/0";
        ledger.TakeRemote(Room, Room, pot, 0);
        ledger.TakeRemote(Room, Room, Kill, 0);
        ledger.Clear();
        Assert.True(ledger.Spawned(Room, pot, 0, new Coin()));
        Assert.False(ledger.Spawned(Room, Kill, 0, new Coin()));
    }

    // a take in a room this game is not in: an object's fling there is not this visit's; a kill's still is
    [Fact]
    public void A_take_in_another_room_keeps_only_kills() {
        var ledger = new CoinLedger<Coin>();
        ledger.TakeRemote("Bone_05", Room, "Bone_05:Pot#1/0", 0);
        ledger.TakeRemote("Bone_05", Room, "kill:9/0", 0);
        Assert.True(ledger.Spawned("Bone_05", "Bone_05:Pot#1/0", 0, new Coin()));
        Assert.False(ledger.Spawned("Bone_05", "kill:9/0", 0, new Coin()));
    }

    // (final review #1, #2) only a synced kill's coins are numbered: a room object's per-visit counts drifted between
    // games (a friend entering late paid hits twice), and each player's own thief-charm coins shared one key
    [Fact]
    public void A_synced_kills_coins_are_shared() =>
        Assert.Equal(CoinRule.Fling.Shared, CoinRule.Of(kill: "kill:7", foreignHit: false));

    [Fact]
    public void Another_players_hit_flings_nothing_here() =>
        Assert.Equal(CoinRule.Fling.None, CoinRule.Of(kill: null, foreignHit: true));

    [Fact]
    public void This_games_own_hit_flings_its_own_coins() {
        Assert.Equal(CoinRule.Fling.Own, CoinRule.Of(kill: null, foreignHit: false));
        Assert.Equal(CoinRule.Fling.Own, CoinRule.Of(kill: "", foreignHit: false));  // an unsynced enemy's kill
    }

    // (0.3.27) the player's own break is flung here, numbered under a source only this game makes, and sent: the other
    // games fling the same coins, so everyone sees them and the first touch pays
    [Fact]
    public void This_games_players_break_is_mirrored() {
        Assert.Equal(CoinRule.Fling.Mirrored, CoinRule.Of(kill: null, foreignHit: false, localHit: true));
        Assert.Equal(CoinRule.Fling.None, CoinRule.Of(kill: null, foreignHit: true, localHit: true));  // theirs comes in
        Assert.Equal(CoinRule.Fling.Shared, CoinRule.Of(kill: "kill:7", foreignHit: false, localHit: true));
        Assert.Equal(CoinRule.Fling.Own, CoinRule.Of(kill: "", foreignHit: false, localHit: true));
    }

    // (0.3.50) a rock through a pot breaks it in every game: the same coins in all, each paid once
    [Fact]
    public void What_the_world_breaks_has_the_same_coins_in_every_game() {
        Assert.Equal(CoinRule.Fling.Shared, CoinRule.Of(kill: null, foreignHit: false, worldBreak: true));
        Assert.Equal(CoinRule.Fling.Mirrored, CoinRule.Of(kill: null, foreignHit: false, localHit: true, worldBreak: true));
        Assert.Equal(CoinRule.Fling.None, CoinRule.Of(kill: null, foreignHit: true, worldBreak: true));
        Assert.Equal(CoinRule.Fling.Own, CoinRule.Of(kill: "", foreignHit: false, worldBreak: true));
        Assert.Equal("break:Pot (1)@12.5,-3.0", CoinRule.BreakSource("Pot (1)", 12.52f, -3f));

        var here = new CoinLedger<object>();
        var coin = new object();
        Assert.True(here.Spawned("Bone_04", "break:Pot@1.0,2.0/0", 0, coin));
        Assert.Same(coin, here.TakeRemote("Bone_04", "Bone_04", "break:Pot@1.0,2.0/0", 0));
        Assert.False(here.TakeLocal("Bone_04", "break:Pot@1.0,2.0/0", 0));  // paid in the other game
    }

    [Fact]
    public void The_server_gives_a_coin_to_the_first_take() {
        var claims = new CoinClaims();
        Assert.True(claims.First("Bone_04|kill:7/0|3", 100.0));
        Assert.False(claims.First("Bone_04|kill:7/0|3", 100.2));
        Assert.True(claims.First("Bone_04|kill:7/0|4", 100.2));
    }

    // two takes of one coin come within a round trip of each other; later the other game has removed it
    [Fact]
    public void The_servers_claims_are_forgotten_after_a_while() {
        var claims = new CoinClaims();
        claims.First("Bone_04:Pot#1/0|0", 100.0);
        Assert.True(claims.First("Bone_04:Pot#1/0|0", 100.0 + CoinClaims.KeepSeconds + 1));
    }
}
