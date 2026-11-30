using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class HandoverRulesTests {
    [Fact]
    public void An_end_event_outranks_a_frame_event() =>
        Assert.Equal("FINISHED", HandoverExitChoice.Choose(new[] {
            ("animationTriggerEvent", "HIT"), ("animationCompleteEvent", "FINISHED")
        }));

    [Fact]
    public void Without_an_end_event_the_first_is_chosen() =>
        Assert.Equal("LEFT", HandoverExitChoice.Choose(new[] { ("trueEvent", "LEFT"), ("falseEvent", "RIGHT") }));

    [Fact]
    public void No_event_gives_none() =>
        Assert.Null(HandoverExitChoice.Choose(new (string, string)[0]));

    [Fact]
    public void A_clip_played_once_stops_at_its_last_frame() =>
        Assert.Equal(9, HandoverFrame.Reached(elapsed: 5f, fps: 12f, frames: 10, loops: false));

    [Fact]
    public void A_looping_clip_goes_round() =>
        Assert.Equal(2, HandoverFrame.Reached(elapsed: 1f, fps: 12f, frames: 10, loops: true));

    [Fact]
    public void No_time_gives_the_first_frame() =>
        Assert.Equal(0, HandoverFrame.Reached(elapsed: 0f, fps: 12f, frames: 10, loops: false));
}
