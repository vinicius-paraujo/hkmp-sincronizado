using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class HandoverSettledTests {
    [Fact]
    public void A_closed_gate_waiting_for_another_machine_to_open_it_only_waits() =>
        Assert.True(HandoverSettled.IsSettled(new[] { ("BG OPEN", true) }, new[] { "EnemyKillShake" }));

    [Fact]
    public void A_removal_whose_only_way_out_leads_nowhere_only_waits() =>
        Assert.True(HandoverSettled.IsSettled(new[] { ("FINISHED", false) }, new[] { "CENTIPEDE DEATH" }));

    [Fact]
    public void A_state_that_ends_itself_by_its_own_action_is_still_running() =>
        Assert.False(HandoverSettled.IsSettled(new[] { ("FINISHED", true) }, new[] { "FINISHED" }));

    [Fact]
    public void An_idle_enemy_that_alerts_itself_is_still_running() =>
        Assert.False(HandoverSettled.IsSettled(new[] { ("ALERT", true) }, new[] { "ALERT", "" }));
}
