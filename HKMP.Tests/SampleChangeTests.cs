using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class SampleChangeTests {
    [Fact]
    public void The_first_sample_is_logged() {
        Assert.True(new SampleChange().Differs(1f, 2f, 0f, 0f, "host"));
    }

    // A turret that sleeps for the whole session filled most of a session log with the same line every second.
    [Fact]
    public void A_sample_that_repeats_the_last_one_is_not_logged() {
        var change = new SampleChange();
        change.Differs(1f, 2f, 0f, 0f, "replica, clip 'none'");
        Assert.False(change.Differs(1f, 2f, 0f, 0f, "replica, clip 'none'"));
    }

    [Fact]
    public void A_body_that_moved_beyond_the_margin_is_logged() {
        var change = new SampleChange();
        change.Differs(1f, 2f, 0f, 0f, "host");
        Assert.False(change.Differs(1f + SampleChange.PositionMargin / 2, 2f, 0f, 0f, "host"));
        Assert.True(change.Differs(1f + SampleChange.PositionMargin * 2, 2f, 0f, 0f, "host"));
    }

    // Compared with every sample instead of the last logged one, a slow drift would never add up to the margin.
    [Fact]
    public void A_slow_drift_is_logged_once_it_adds_up_to_the_margin() {
        var change = new SampleChange();
        change.Differs(0f, 0f, 0f, 0f, "host");
        var step = SampleChange.PositionMargin * 0.4f;
        Assert.False(change.Differs(step, 0f, 0f, 0f, "host"));
        Assert.False(change.Differs(step * 2, 0f, 0f, 0f, "host"));
        Assert.True(change.Differs(step * 3, 0f, 0f, 0f, "host"));
    }

    [Fact]
    public void A_change_of_velocity_is_logged() {
        var change = new SampleChange();
        change.Differs(0f, 0f, 0f, 0f, "host");
        Assert.True(change.Differs(0f, 0f, 0f, -5f, "host"));
    }

    [Fact]
    public void A_change_of_role_clip_or_state_is_logged() {
        var change = new SampleChange();
        change.Differs(0f, 0f, 0f, 0f, "replica, clip 'Idle', host states Control=Idle");
        Assert.True(change.Differs(0f, 0f, 0f, 0f, "replica, clip 'Attack', host states Control=Idle"));
        Assert.True(change.Differs(0f, 0f, 0f, 0f, "replica, clip 'Attack', host states Control=Attack"));
        Assert.True(change.Differs(0f, 0f, 0f, 0f, "host, clip 'Attack', states Control=Attack"));
    }
}
