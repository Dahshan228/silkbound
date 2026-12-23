using System.Collections.Generic;
using System.Linq;
using Xunit;
using static BossRule.PlayerListLayout;

namespace BossRule.Tests;

public class PlayerListTests {
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 4)]
    [InlineData(40, 4)]
    [InlineData(41, 3)]
    [InlineData(80, 3)]
    [InlineData(81, 2)]
    [InlineData(150, 2)]
    [InlineData(151, 1)]
    [InlineData(5000, 1)]
    public void Bars_fill_by_ping(int milliseconds, int bars) => Assert.Equal(bars, Bars(milliseconds));

    [Fact]
    public void Text_shows_milliseconds_or_a_dash() {
        Assert.Equal("-", Text(0));
        Assert.Equal("-", Text(-3));
        Assert.Equal("42 ms", Text(42));
    }

    [Fact]
    public void A_ping_is_stale_only_after_six_seconds() {
        Assert.False(IsStale(10f, 4f));      // exactly 6 s old: still shown
        Assert.True(IsStale(10.01f, 4f));
        Assert.False(IsStale(10f, 10.5f));   // a clock that has not caught up yet: not stale
        Assert.False(IsStale(10f, 9f, staleAfter: 2f));
        Assert.True(IsStale(11.5f, 9f, staleAfter: 2f));
    }

    [Fact]
    public void Fresh_finds_a_players_ping_until_it_goes_stale() {
        var pings = new Dictionary<ushort, (ushort Milliseconds, float At)> {
            [3] = (45, 10f),
            [7] = (120, 1f)
        };
        Assert.Equal(45, Fresh(3, pings, 12f));
        Assert.Null(Fresh(7, pings, 12f));   // 11 s old
        Assert.Null(Fresh(9, pings, 12f));   // never heard
    }

    [Fact]
    public void Rows_put_the_local_player_first_then_the_others_by_id() {
        var rows = Rows(new ushort[] { 9, 3, 5, 3 });
        Assert.Equal(4, rows.Length);
        Assert.True(rows[0].Self);
        Assert.Equal(new ushort[] { 3, 5, 9 }, rows.Skip(1).Select(r => r.Id).ToArray());
        Assert.DoesNotContain(rows.Skip(1), r => r.Self);
    }

    [Fact]
    public void Alone_only_the_local_row_shows() {
        var rows = Rows(System.Array.Empty<ushort>());
        Assert.Single(rows);
        Assert.True(rows[0].Self);
    }

    [Fact]
    public void Opening_takes_longer_than_closing() {
        Assert.Equal(0.5f, Animate(0f, true, OpenSeconds / 2f), 3);
        Assert.Equal(0.5f, Animate(1f, false, CloseSeconds / 2f), 3);
        Assert.Equal(1f, Animate(1f, true, 1f));
        Assert.Equal(0f, Animate(0f, false, 1f));
        Assert.Equal(0.25f, Animate(0.25f, true, 0f));
    }

    [Fact]
    public void Ease_is_a_smooth_step_from_zero_to_one() {
        Assert.Equal(0f, Ease(0f));
        Assert.Equal(0.5f, Ease(0.5f));
        Assert.Equal(1f, Ease(1f));
        Assert.True(Ease(0.25f) < 0.25f);
        Assert.True(Ease(0.75f) > 0.75f);
    }

    [Fact]
    public void Host_ids_follow_the_latest_ping() {
        var hosts = new HashSet<ushort>();
        NoteHost(hosts, 5, true);
        NoteHost(hosts, 3, true);
        NoteHost(hosts, 5, false);
        Assert.Equal(new ushort[] { 3 }, hosts.OrderBy(id => id));
    }

    [Fact]
    public void The_host_tag_shows_on_the_local_row_only_when_hosting() {
        var hosts = new HashSet<ushort> { 3 };
        Assert.True(ShowHost(true, true, 0, hosts));
        Assert.False(ShowHost(true, false, 0, hosts));
        Assert.True(ShowHost(false, false, 3, hosts));
        Assert.False(ShowHost(false, false, 4, hosts));
    }
}
