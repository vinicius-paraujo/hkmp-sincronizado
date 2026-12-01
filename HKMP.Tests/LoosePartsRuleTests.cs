using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class LoosePartsRuleTests {
    [Fact]
    public void The_scene_host_shows_the_parts_of_the_original_it_runs_and_hides_the_replicas() =>
        Assert.Equal((true, false), LoosePartsRule.Shown(host: true, determined: true, keepsOriginalOn: false));

    [Fact]
    public void Another_player_shows_the_replicas_parts_and_hides_those_of_an_original_it_no_longer_runs() =>
        Assert.Equal((false, true), LoosePartsRule.Shown(host: false, determined: true, keepsOriginalOn: false));

    [Fact]
    public void An_original_kept_on_everywhere_keeps_its_parts() =>
        Assert.Equal((true, true), LoosePartsRule.Shown(host: false, determined: true, keepsOriginalOn: true));

    [Fact]
    public void Nothing_changes_before_the_scene_host_is_known() =>
        Assert.Null(LoosePartsRule.Shown(host: false, determined: false, keepsOriginalOn: false));
}
