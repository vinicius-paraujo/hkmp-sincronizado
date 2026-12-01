using Hkmp.Game.Client.Entity;
using Xunit;

namespace Sincroniza.Barrier.Tests {
    public class HandoverPositionTests {
        [Fact]
        public void A_still_hidden_boss_keeps_its_own_place_instead_of_the_fallen_replica() =>
            Assert.Equal(-12f, HandoverPosition.Choose(false, -1106f, -12f));

        [Fact]
        public void A_moving_boss_continues_from_the_last_position_the_previous_host_sent() =>
            Assert.Equal(19.7f, HandoverPosition.Choose(true, 19.7f, -12f));

        [Fact]
        public void A_summoned_enemy_released_here_stays_where_its_carrier_released_it() =>
            Assert.Equal(72.3f, HandoverPosition.Choose(true, 10.1f, 134.5f,
                releasedHere: true, current: 72.3f));

        [Fact]
        public void An_enemy_not_released_here_takes_the_position_the_previous_host_sent() =>
            Assert.Equal(69.6f, HandoverPosition.Choose(true, 69.6f, 134.5f,
                releasedHere: false, current: 10.1f));

        [Fact]
        public void An_enemy_this_clients_arena_brought_in_meanwhile_stays_where_it_was_brought() =>
            Assert.True(HandoverPosition.MovedHere(handedOver: true, distance: 128f, keptOn: false, carriedHere: false));

        [Fact]
        public void An_enemy_left_where_it_was_handed_over_takes_the_previous_hosts_position() =>
            Assert.False(HandoverPosition.MovedHere(handedOver: true, distance: 0.001f, keptOn: false, carriedHere: false));

        [Fact]
        public void An_enemy_never_handed_over_here_has_no_place_to_compare_with() =>
            Assert.False(HandoverPosition.MovedHere(handedOver: false, distance: 128f, keptOn: false, carriedHere: false));

        [Fact]
        public void An_original_kept_on_moves_by_itself_and_takes_the_previous_hosts_position() =>
            Assert.False(HandoverPosition.MovedHere(handedOver: true, distance: 5f, keptOn: true, carriedHere: false));

        [Fact]
        public void An_enemy_still_inside_its_carrier_only_followed_it_and_takes_the_previous_hosts_position() =>
            Assert.False(HandoverPosition.MovedHere(handedOver: true, distance: 5.6f, keptOn: false, carriedHere: true));
    }
}
