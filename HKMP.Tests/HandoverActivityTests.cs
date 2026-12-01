using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class HandoverActivityTests {
    [Fact]
    public void A_replica_switched_off_on_this_copy_alone_comes_back_on_when_the_host_last_showed_it_alive() =>
        Assert.True(HandoverActivity.OriginalActive(reportedShown: true, reportedAlive: true,
            replicaActive: false, replicaDead: false));

    [Fact]
    public void An_enemy_that_really_died_stays_dead_and_does_not_revive() =>
        Assert.False(HandoverActivity.OriginalActive(reportedShown: true, reportedAlive: true,
            replicaActive: true, replicaDead: true));

    [Fact]
    public void An_enemy_the_host_last_reported_dead_stays_off() =>
        Assert.False(HandoverActivity.OriginalActive(reportedShown: true, reportedAlive: false,
            replicaActive: true, replicaDead: false));

    [Fact]
    public void An_enemy_the_host_last_hid_stays_hidden() =>
        Assert.False(HandoverActivity.OriginalActive(reportedShown: false, reportedAlive: true,
            replicaActive: true, replicaDead: false));

    [Fact]
    public void A_replica_shows_what_the_host_shows_even_inside_another_entity() =>
        Assert.True(HandoverActivity.ReplicaShown(shown: true, alive: true));

    [Fact]
    public void A_replica_of_a_hidden_or_dead_original_is_not_drawn() {
        Assert.False(HandoverActivity.ReplicaShown(shown: false, alive: true));
        Assert.False(HandoverActivity.ReplicaShown(shown: true, alive: false));
    }

    [Fact]
    public void Without_a_report_the_replica_decides() {
        Assert.True(HandoverActivity.OriginalActive(null, null, replicaActive: true, replicaDead: false));
        Assert.False(HandoverActivity.OriginalActive(null, null, replicaActive: false, replicaDead: false));
    }

    [Fact]
    public void Handing_over_back_and_forth_keeps_the_enemy_alive_and_shown() {
        // A to B, then back to A: each new host receives what the previous one showed.
        var onB = HandoverActivity.OriginalActive(true, true, replicaActive: true, replicaDead: false);
        var onA = HandoverActivity.OriginalActive(onB, onB, replicaActive: false, replicaDead: false);
        Assert.True(onB);
        Assert.True(onA);
    }

    [Fact]
    public void BodyReleasedHereStaysFree() {
        Assert.False(HandoverActivity.StaysCarried(reportedCarried: true, carriedHere: false));
    }

    [Fact]
    public void BodyStillInsideOnBothStaysCarried() {
        Assert.True(HandoverActivity.StaysCarried(reportedCarried: true, carriedHere: true));
    }

    [Fact]
    public void BodyReportedFreeIsNotCarried() {
        Assert.False(HandoverActivity.StaysCarried(reportedCarried: false, carriedHere: true));
    }

    [Fact]
    public void A_body_this_copy_released_while_the_previous_host_still_carried_it_counts_as_released_here() =>
        Assert.True(HandoverActivity.ReleasedHere(reportedCarried: true, carriedHere: false));

    [Fact]
    public void A_body_still_inside_its_carrier_on_both_copies_is_not_released_here() =>
        Assert.False(HandoverActivity.ReleasedHere(reportedCarried: true, carriedHere: true));

    [Fact]
    public void Taken_back_before_any_report_the_body_is_as_this_copy_handed_it_over() {
        Assert.True(HandoverActivity.LastKnownCarried(null, carriedWhenHandedOver: true));
        Assert.False(HandoverActivity.LastKnownCarried(null, carriedWhenHandedOver: false));
    }

    [Fact]
    public void The_previous_hosts_report_prevails_over_what_this_copy_last_knew() {
        Assert.False(HandoverActivity.LastKnownCarried(false, carriedWhenHandedOver: true));
        Assert.True(HandoverActivity.LastKnownCarried(true, carriedWhenHandedOver: false));
    }

    [Fact]
    public void A_body_the_previous_host_already_released_is_not_released_here() =>
        Assert.False(HandoverActivity.ReleasedHere(reportedCarried: false, carriedHere: false));
}
