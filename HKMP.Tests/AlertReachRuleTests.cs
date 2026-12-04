using Hkmp.Game.Client;
using Xunit;

namespace HKMP.Tests;

public class AlertReachRuleTests {
    [Fact]
    public void Another_players_body_inside_the_range_alerts_the_enemy() {
        Assert.True(AlertReachRule.Counts(true, true, true, true));
    }

    [Fact]
    public void A_body_outside_the_range_does_not_alert_it() {
        Assert.False(AlertReachRule.Counts(true, true, true, false));
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void A_body_a_contact_would_not_reach_does_not_alert_it(bool active, bool enabled, bool layersCollide) {
        Assert.False(AlertReachRule.Counts(active, enabled, layersCollide, true));
    }
}
