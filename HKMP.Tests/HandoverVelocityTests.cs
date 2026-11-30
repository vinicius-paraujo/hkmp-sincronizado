using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class HandoverVelocityTests {
    [Fact]
    public void An_entity_moving_steadily_keeps_its_velocity() {
        var velocity = new HandoverVelocity();
        velocity.Received(10f, 5f, 1.0f);
        velocity.Received(9.5f, 5.25f, 1.05f);
        velocity.Received(9f, 5.5f, 1.1f);
        var (x, y) = velocity.At(1.15f);
        Assert.Equal(-10f, x, 3);
        Assert.Equal(5f, y, 3);
    }

    [Fact]
    public void Positions_that_arrive_together_tell_no_speed() {
        var velocity = new HandoverVelocity();
        velocity.Received(10f, 5f, 1.0f);
        velocity.Received(12f, 5f, 1.001f);
        Assert.Equal((0f, 0f), velocity.At(1.01f));
    }

    [Fact]
    public void Only_the_recent_positions_count() {
        var velocity = new HandoverVelocity();
        velocity.Received(0f, 0f, 0.0f);
        velocity.Received(10f, 0f, 1.0f);
        velocity.Received(11f, 0f, 1.1f);
        velocity.Received(12f, 0f, 1.2f);
        var (x, _) = velocity.At(1.25f);
        Assert.Equal(10f, x, 3);
    }

    [Fact]
    public void An_entity_that_sent_no_position_for_a_while_stood_still() {
        var velocity = new HandoverVelocity();
        velocity.Received(10f, 5f, 1.0f);
        velocity.Received(9f, 5f, 1.1f);
        Assert.Equal((0f, 0f), velocity.At(1.1f + HandoverVelocity.StillAfter + 0.01f));
    }

    [Fact]
    public void A_single_position_tells_no_velocity() {
        var velocity = new HandoverVelocity();
        velocity.Received(10f, 5f, 1.0f);
        Assert.Equal((0f, 0f), velocity.At(1.05f));
    }

    [Fact]
    public void Positions_from_before_a_turn_as_host_are_forgotten() {
        var velocity = new HandoverVelocity();
        velocity.Received(10f, 5f, 1.0f);
        velocity.Received(9f, 5f, 1.1f);
        velocity.Clear();
        velocity.Received(20f, 5f, 3.0f);
        Assert.Equal((0f, 0f), velocity.At(3.05f));
    }
}
