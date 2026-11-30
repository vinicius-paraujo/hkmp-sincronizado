using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class ControllerDecisionTests {
    [Fact]
    public void A_summoner_holding_its_enemy_is_a_controller() =>
        Assert.True(ControllerDecision.IsController(isEntity: false, hasMachine: true, holdsEntity: true));

    [Fact]
    public void An_object_that_only_names_an_entity_is_no_controller() =>
        Assert.False(ControllerDecision.IsController(isEntity: false, hasMachine: true, holdsEntity: false));

    [Fact]
    public void An_entity_is_never_a_controller_of_its_own() =>
        Assert.False(ControllerDecision.IsController(isEntity: true, hasMachine: true, holdsEntity: true));

    [Fact]
    public void A_plain_container_without_a_machine_is_no_controller() =>
        Assert.False(ControllerDecision.IsController(isEntity: false, hasMachine: false, holdsEntity: true));
}
