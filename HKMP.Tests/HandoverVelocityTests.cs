using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class HandoverVelocityTests {
    [Fact]
    public void An_entity_keeps_the_velocity_its_host_reported() {
        var velocity = new HandoverVelocity();
        velocity.Reported(-10f, 5f, 1.0f);
        velocity.Moved(1.1f);
        Assert.Equal((-10f, 5f), velocity.At(1.15f));
    }

    // Hornet's dash sets its velocity once on entering and ends only at a wall; a handover in its first frames saw
    // too few positions to guess the velocity, and she stood still in the air for good.
    [Fact]
    public void A_velocity_set_a_moment_ago_counts_before_any_position_shows_it() {
        var velocity = new HandoverVelocity();
        velocity.Moved(0.0f);
        velocity.Reported(25f, -24f, 1.0f);
        Assert.Equal((25f, -24f), velocity.At(1.02f));
    }

    [Fact]
    public void The_latest_report_counts() {
        var velocity = new HandoverVelocity();
        velocity.Reported(25f, -24f, 1.0f);
        velocity.Reported(0f, 0f, 1.1f);
        Assert.Equal((0f, 0f), velocity.At(1.15f));
    }

    [Fact]
    public void An_entity_whose_host_sent_nothing_for_a_while_stood_still() {
        var velocity = new HandoverVelocity();
        velocity.Reported(-10f, 0f, 1.0f);
        velocity.Moved(1.1f);
        Assert.Equal((0f, 0f), velocity.At(1.1f + HandoverVelocity.StillAfter + 0.01f));
    }

    [Fact]
    public void Positions_alone_tell_no_velocity() {
        var velocity = new HandoverVelocity();
        velocity.Moved(1.0f);
        velocity.Moved(1.05f);
        Assert.Equal((0f, 0f), velocity.At(1.1f));
    }

    [Fact]
    public void What_was_received_before_a_turn_as_host_is_forgotten() {
        var velocity = new HandoverVelocity();
        velocity.Reported(-10f, 0f, 1.0f);
        velocity.Clear();
        velocity.Moved(3.0f);
        Assert.Equal((0f, 0f), velocity.At(3.05f));
    }

    [Fact]
    public void The_log_says_when_no_velocity_was_received() =>
        Assert.Equal("no velocity received", new HandoverVelocity().Why(1f));

    [Fact]
    public void The_log_says_when_the_last_news_is_too_old() {
        var velocity = new HandoverVelocity();
        velocity.Reported(1f, 0f, 1.0f);
        Assert.Equal("no news for 0.50 s, taken as still", velocity.Why(1.5f));
    }

    [Fact]
    public void The_log_says_the_velocity_came_from_the_previous_host() {
        var velocity = new HandoverVelocity();
        velocity.Reported(1f, 0f, 1.0f);
        velocity.Moved(1.2f);
        Assert.Equal("reported by the previous host, the last news 0.10 s old", velocity.Why(1.3f));
    }
}
