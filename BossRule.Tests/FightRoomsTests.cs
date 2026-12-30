using System;
using System.Collections.Concurrent;
using System.Threading;
using Xunit;

namespace BossRule.Tests;

public class FightRoomsTests {
    [Fact]
    public void A_leave_on_another_thread_while_fights_start_breaks_nothing() {
        // SSMP handles packets on its network thread, and a timed-out player's leave on that player's send thread
        var rooms = new FightRooms();
        var errors = new ConcurrentQueue<Exception>();

        Thread Run(Action<int> step) {
            var thread = new Thread(() => {
                try {
                    for (var i = 0; i < 5_000; i++) step(i);
                } catch (Exception e) {
                    errors.Enqueue(e);
                }
            });
            thread.Start();
            return thread;
        }

        var starts = Run(i => rooms.Start($"Room_{i}", "flag", new ushort[] { 1, 2 }));
        var leaves = Run(_ => rooms.Left(1));
        Assert.True(starts.Join(TimeSpan.FromSeconds(60)) && leaves.Join(TimeSpan.FromSeconds(60)), "a thread hung");
        Assert.Empty(errors);
    }

    [Fact]
    public void A_leave_ends_the_fights_it_empties_in_other_rooms_only() {
        var rooms = new FightRooms();
        rooms.Start("Ant_19", "defeatedBoneFlyerGiant", new ushort[] { 1, 2 });
        rooms.Start("Library_13", "defeatedTrobbio", new ushort[] { 1 });
        Assert.Equal(OutcomeKind.Watch, rooms.Downed("Ant_19", 2)!.Kind);
        var ended = rooms.Left(1, stillIn: "Library_13");
        var (scene, outcome) = Assert.Single(ended);
        Assert.Equal("Ant_19", scene);
        Assert.Equal(OutcomeKind.Wiped, outcome.Kind);
        Assert.Equal(new ushort[] { 2 }, outcome.Players);
        Assert.Equal(OutcomeKind.Won, rooms.BossDefeated("Library_13")!.Kind);
    }

    [Fact]
    public void Watchers_are_a_running_fights_downed_only() {
        // (Rebind) the server's "up in the room" leaves a fight's watchers out
        var rooms = new FightRooms();
        Assert.Empty(rooms.Watchers("Ant_19"));
        rooms.Start("Ant_19", "defeatedBoneFlyerGiant", new ushort[] { 1, 2, 3 });
        rooms.Downed("Ant_19", 2);
        Assert.Equal(new ushort[] { 2 }, rooms.Watchers("Ant_19"));
        rooms.BossDefeated("Ant_19");
        Assert.Empty(rooms.Watchers("Ant_19"));
    }

    // (0.3.54) Lost Lace, 2026-12-30: a friend who dived in after the start was in no fight, and died for good in it
    [Fact]
    public void One_who_comes_into_a_running_fight_fights_in_it() {
        var rooms = new FightRooms();
        Assert.Null(rooms.Running("Abyss_Cocoon", 2));
        rooms.Start("Abyss_Cocoon", "silkbound:lostLace", new ushort[] { 1, 3 });
        rooms.Downed("Abyss_Cocoon", 3);
        Assert.Null(rooms.Running("Abyss_Cocoon", 1));   // already in it
        Assert.Null(rooms.Running("Abyss_Cocoon", 3));
        var running = rooms.Running("Abyss_Cocoon", 2)!.Value;
        Assert.Equal(("silkbound:lostLace", 1, 3), (running.Flag, Assert.Single(running.Fighters), Assert.Single(running.Watchers)));
        Assert.Equal(new ushort[] { 1, 2 }, rooms.Joined("Abyss_Cocoon", 2)!.Value.Fighters);
        Assert.Equal(OutcomeKind.Watch, rooms.Downed("Abyss_Cocoon", 1)!.Kind);   // the late one fights on
        Assert.Equal(OutcomeKind.Wiped, rooms.Downed("Abyss_Cocoon", 2)!.Kind);
        Assert.Null(rooms.Joined("Abyss_Cocoon", 2));
    }
}
