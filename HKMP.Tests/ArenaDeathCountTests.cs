using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class ArenaDeathCountTests {
    [Fact]
    public void A_death_taken_on_counts_in_this_clients_arena() =>
        Assert.True(ArenaDeathCount.Needed(hasArena: true, originalTold: false, bodyTold: false));

    [Fact]
    public void A_death_the_replica_already_counted_does_not_count_twice() =>
        Assert.False(ArenaDeathCount.Needed(hasArena: true, originalTold: false, bodyTold: true));

    [Fact]
    public void A_death_the_original_already_counted_does_not_count_twice() =>
        Assert.False(ArenaDeathCount.Needed(hasArena: true, originalTold: true, bodyTold: false));

    [Fact]
    public void An_enemy_outside_an_arena_counts_nowhere() =>
        Assert.False(ArenaDeathCount.Needed(hasArena: false, originalTold: false, bodyTold: false));
}
