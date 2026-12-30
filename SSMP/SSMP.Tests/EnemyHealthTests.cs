using System;
using System.Linq;
using SSMP.Game.Server;
using Xunit;

namespace SSMP.Tests;

public class EnemyHealthTests {
    private static byte[] Told(int from, int to, uint epoch = 1) =>
        BitConverter.GetBytes(from).Concat(BitConverter.GetBytes(to)).Concat(BitConverter.GetBytes(epoch)).Concat(new byte[9]).ToArray();

    private static int Health(byte[] kept) => BitConverter.ToInt32(kept, 4);

    [Fact]
    public void Two_players_hits_at_the_same_time_both_count() {
        // Lost Lace, 2026-12-30: the friend's 80 and the host's 8, each from 1384; whoever came in then was told 1376
        Assert.Equal(1296, Health(EnemyHealth.Keep(EnemyHealth.Keep(Told(1400, 1384), Told(1384, 1304)), Told(1384, 1376))));
    }

    [Fact]
    public void The_runners_own_word_and_a_new_scene_hosts_start_over() {
        Assert.Equal(900, Health(EnemyHealth.Keep(Told(1384, 1304), Told(900, 900))));
        Assert.Equal(700, Health(EnemyHealth.Keep(Told(1384, 1304, 1), Told(710, 700, 2))));
        Assert.Equal(700, Health(EnemyHealth.Keep(Told(710, 700, 2), Told(1384, 1304, 1))));   // a late one of the last host
    }
}
