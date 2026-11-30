using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class HandoverClipTests {
    [Fact]
    public void An_attack_goes_on_with_the_clip_its_state_plays() =>
        Assert.True(HandoverClip.Resumes("DSlash", new[] { "DSlash" }));

    [Fact]
    public void A_late_walk_does_not_replace_the_clip_a_wind_up_waits_for() =>
        Assert.False(HandoverClip.Resumes("Walk B", new[] { "Attack Antic" }));

    [Fact]
    public void A_state_that_plays_no_clip_shows_the_reported_one() =>
        Assert.True(HandoverClip.Resumes("Idle", new string[0]));

    [Fact]
    public void Without_a_reported_clip_the_state_keeps_its_own() =>
        Assert.False(HandoverClip.Resumes("", new[] { "Attack Antic" }));
}
