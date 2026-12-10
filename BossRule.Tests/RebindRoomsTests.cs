using System.Linq;
using Xunit;

namespace BossRule.Tests;

public class RebindRoomsTests {
    private static readonly ushort[] None = [];

    private static RebindRooms Downed(ushort id = 1, params ushort[] up) {
        var r = new RebindRooms();
        r.Down(id, "R", up.Length == 0 ? [2] : up);
        return r;
    }

    [Fact]
    public void Down_with_a_friend_up_is_news_for_the_room() {
        var news = new RebindRooms().Down(1, "R", [2]);
        Assert.Equal([new RebindNews(RebindKind.Down, 1, "R", 0)], news);
    }

    [Fact]
    public void Down_with_no_one_up_ends_at_once() {
        var r = new RebindRooms();
        Assert.Equal([new RebindNews(RebindKind.Ended, 1, "R", 0)], r.Down(1, "R", None));
        Assert.Empty(r.DownedIn("R"));
    }

    [Fact]
    public void Last_up_going_down_ends_every_window() {
        var r = Downed();
        var news = r.Down(2, "R", None);
        Assert.Equal(new ushort[] { 1, 2 }, news.Where(n => n.Kind == RebindKind.Ended).Select(n => n.Player).OrderBy(p => p));
        Assert.Empty(r.DownedIn("R"));
    }

    [Fact]
    public void Done_frees_with_the_heal() {
        var r = Downed();
        Assert.Empty(r.Begun(2, 1));
        Assert.Equal([new RebindNews(RebindKind.Freed, 1, "R", 3)], r.Done(2, 1, 3));
        Assert.Empty(r.DownedIn("R"));
    }

    [Fact]
    public void Expired_ends_without_a_pending_rescue() {
        Assert.Equal([new RebindNews(RebindKind.Ended, 1, "R", 0)], Downed().Expired(1));
    }

    [Fact]
    public void Expired_waits_for_a_begun_bind() {
        var r = Downed();
        r.Begun(2, 1);
        Assert.Empty(r.Expired(1));
        Assert.Equal([new RebindNews(RebindKind.Freed, 1, "R", 3)], r.Done(2, 1, 3));
    }

    [Fact]
    public void Failed_after_expiry_ends() {
        var r = Downed();
        r.Begun(2, 1);
        r.Expired(1);
        Assert.Equal([new RebindNews(RebindKind.Ended, 1, "R", 0)], r.Failed(2, 1));
    }

    [Fact]
    public void Failed_before_expiry_keeps_the_window() {
        var r = Downed();
        r.Begun(2, 1);
        Assert.Empty(r.Failed(2, 1));
        Assert.Equal([new RebindNews(RebindKind.Ended, 1, "R", 0)], r.Expired(1));
    }

    // the window ended before the Bind's start reached the server: the rescuer alone hears Failed, with its heal back
    [Fact]
    public void Done_after_ended_gives_the_rescuer_their_heal_back() {
        var r = Downed();
        r.Expired(1);
        var news = Assert.Single(r.Done(2, 1, 3, "R"));
        Assert.Equal(new RebindNews(RebindKind.Failed, 2, "R", 3), news);
    }

    // 3+ players: two Binds at one cocoon, the second's Done after the first freed them
    [Fact]
    public void A_second_rescuers_done_gets_its_heal_back() {
        var r = Downed(1, 2, 3);
        Assert.Equal(RebindKind.Freed, Assert.Single(r.Done(2, 1, 3, "R")).Kind);
        Assert.Equal(new RebindNews(RebindKind.Failed, 3, "R", 2), Assert.Single(r.Done(3, 1, 2, "R")));
    }

    // 3+ players: one who comes in after a down hears it, with the seconds gone, and only that room's
    [Fact]
    public void A_player_coming_in_hears_the_rooms_downs_with_their_time_gone() {
        var now = 100.0;
        var r = new RebindRooms(() => now);
        r.Down(1, "R", [2]);
        r.Down(4, "Other", [5]);
        now = 107.6;
        Assert.Equal(new RebindNews(RebindKind.Down, 1, "R", 0, 7), Assert.Single(r.DownsFor("R")));
        Assert.Empty(r.DownsFor("Empty"));
        r.Done(2, 1, 3, "R");
        Assert.Empty(r.DownsFor("R"));
    }

    [Fact]
    public void A_downed_player_cannot_rescue() {
        var r = Downed();
        r.Down(2, "R", [3]);
        Assert.Empty(r.Begun(2, 1));
        Assert.Empty(r.Done(2, 1, 3));
        Assert.Contains((ushort) 1, r.DownedIn("R"));
    }

    [Fact]
    public void Risen_frees_with_no_heal() {
        Assert.Equal([new RebindNews(RebindKind.Freed, 1, "R", 0)], Downed().Risen(1));
    }

    [Fact]
    public void Rescuer_leaving_with_a_pending_bind_counts_as_failed() {
        var r = Downed();
        r.Begun(2, 1);
        r.Expired(1);
        Assert.Equal([new RebindNews(RebindKind.Ended, 1, "R", 0)], r.Left(2));
    }

    [Fact]
    public void Recheck_with_no_one_up_ends_the_room() {
        var r = Downed();
        Assert.Equal([new RebindNews(RebindKind.Ended, 1, "R", 0)], r.Recheck("R", None));
    }

    [Fact]
    public void Downed_player_leaving_is_dropped_quietly() {
        var r = Downed();
        Assert.Empty(r.Left(1));
        Assert.Empty(r.DownedIn("R"));
    }
}
