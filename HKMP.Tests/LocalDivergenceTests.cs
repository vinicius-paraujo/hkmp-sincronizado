using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class LocalDivergenceTests {
    [Fact]
    public void A_difference_shorter_than_a_late_report_is_not_reported() {
        var watch = new LocalDivergence();
        Assert.Equal(LocalDivergence.Outcome.None, watch.Check(true, 10f));
        Assert.Equal(LocalDivergence.Outcome.None, watch.Check(true, 11.5f));
        Assert.Equal(LocalDivergence.Outcome.None, watch.Check(false, 11.6f));
    }

    [Fact]
    public void A_lasting_difference_is_reported_once_and_its_end_too() {
        var watch = new LocalDivergence();
        watch.Check(true, 10f);
        Assert.Equal(LocalDivergence.Outcome.Started, watch.Check(true, 12f));
        Assert.Equal(LocalDivergence.Outcome.None, watch.Check(true, 20f));
        Assert.Equal(LocalDivergence.Outcome.Ended, watch.Check(false, 21f));
        Assert.Equal(LocalDivergence.Outcome.None, watch.Check(false, 22f));
    }

    [Fact]
    public void A_new_difference_counts_its_time_from_its_own_start() {
        var watch = new LocalDivergence();
        watch.Check(true, 10f);
        watch.Check(false, 11f);
        Assert.Equal(LocalDivergence.Outcome.None, watch.Check(true, 12.5f));
        Assert.Equal(LocalDivergence.Outcome.None, watch.Check(true, 14f));
        Assert.Equal(LocalDivergence.Outcome.Started, watch.Check(true, 14.5f));
    }
}
