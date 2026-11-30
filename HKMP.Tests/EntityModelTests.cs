using System;
using System.Linq;
using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class EntityModelTests {
    [Fact]
    public void Arena_controllers_run_on_every_player() =>
        Assert.Same(EntityModel.Local, EntityModel.Of(EntityType.BattleScene));

    [Fact]
    public void Controllers_run_on_every_player() =>
        Assert.Same(EntityModel.Local, EntityModel.Of(EntityType.Controller));

    [Fact]
    public void Every_other_type_is_followed() {
        var others = Enum.GetValues(typeof(EntityType)).Cast<EntityType>()
            .Where(type => type != EntityType.BattleScene && type != EntityType.Controller);
        Assert.All(others, type => Assert.Same(EntityModel.Followed, EntityModel.Of(type)));
    }

    [Fact]
    public void A_local_entity_runs_its_own_copy_and_is_not_resumed_at_a_handover() {
        Assert.True(EntityModel.Local.KeepsOriginalOn);
        Assert.False(EntityModel.Local.HasReplica);
        Assert.False(EntityModel.Local.AppliesReceivedMachineValues);
        Assert.False(EntityModel.Local.ResumesAtHandover);
        Assert.True(EntityModel.Local.TracksLeftStart);
    }

    [Fact]
    public void A_followed_entity_shows_a_replica_and_is_resumed_at_a_handover() {
        Assert.False(EntityModel.Followed.KeepsOriginalOn);
        Assert.True(EntityModel.Followed.HasReplica);
        Assert.True(EntityModel.Followed.AppliesReceivedMachineValues);
        Assert.True(EntityModel.Followed.ResumesAtHandover);
        Assert.False(EntityModel.Followed.TracksLeftStart);
    }
}
