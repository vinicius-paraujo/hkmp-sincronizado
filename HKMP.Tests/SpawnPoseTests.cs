using Hkmp.Game.Client.Entity.Action;
using UnityEngine;
using Xunit;

namespace HKMP.Tests;

/// <summary>
/// A replica's first states run without data from the host, as when another player's Mawlek Turret is set up, so the
/// spawn is placed where the game's own action would place it.
/// </summary>
public class SpawnPoseTests {
    [Fact]
    public void The_offset_is_added_to_the_spawn_point_and_its_rotation_is_kept() {
        var (position, euler) = SpawnPose.Of(new Vector3(10f, 5f, 0f), new Vector3(0f, 0f, 90f),
            new Vector3(1f, -2f, 0f), null);
        Assert.Equal((11f, 3f, 0f), (position.x, position.y, position.z));
        Assert.Equal(90f, euler.z);
    }

    [Fact]
    public void The_actions_own_rotation_wins_over_the_spawn_points() =>
        Assert.Equal(45f, SpawnPose.Of(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 90f), null,
            new Vector3(0f, 0f, 45f)).Euler.z);

    [Fact]
    public void Without_a_spawn_point_the_offset_is_the_position() {
        var (position, euler) = SpawnPose.Of(null, new Vector3(0f, 0f, 0f), new Vector3(3f, 4f, 0f), null);
        Assert.Equal((3f, 4f), (position.x, position.y));
        Assert.Equal(1f, euler.y);
    }
}
