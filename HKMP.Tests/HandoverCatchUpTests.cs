using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class HandoverCatchUpTests {
    [Fact]
    public void A_summoner_that_went_on_here_keeps_its_own_state() =>
        Assert.False(HandoverCatchUp.Needed(leftStartHere: true, hostState: "Random Pause", ownState: "Enter"));

    [Fact]
    public void An_arena_that_never_started_here_catches_up_with_the_previous_host() =>
        Assert.True(HandoverCatchUp.Needed(leftStartHere: false, hostState: "Wave 2", ownState: "Init"));

    [Fact]
    public void A_machine_that_went_back_to_its_first_state_here_keeps_it() =>
        Assert.False(HandoverCatchUp.Needed(leftStartHere: true, hostState: "Wave 3", ownState: "Init"));

    [Fact]
    public void A_machine_with_no_report_from_the_previous_host_keeps_its_own_state() {
        Assert.False(HandoverCatchUp.Needed(leftStartHere: false, hostState: null, ownState: "Init"));
        Assert.False(HandoverCatchUp.Needed(leftStartHere: false, hostState: "", ownState: "Init"));
    }

    [Fact]
    public void A_machine_already_in_the_reported_state_is_not_entered_again() =>
        Assert.False(HandoverCatchUp.Needed(leftStartHere: false, hostState: "Init", ownState: "Init"));
}
