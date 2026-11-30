using System.Collections.Generic;
using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class KeptEventsTests {
    private static List<string> Deliver(KeptEvents events, Dictionary<int, string> states) {
        var delivered = new List<string>();
        events.Deliver(machine => states[machine], (machine, name) => {
            delivered.Add($"{machine}:{name}");
            // The summoned enemy leaves its idle state once alerted.
            if (name == "ALERT") states[machine] = "Alert";
        }, (_, _, _) => { });
        return delivered;
    }

    [Fact]
    public void An_alert_kept_while_idle_is_delivered_when_the_enemy_is_idle_again() {
        var events = new KeptEvents();
        events.Keep(0, "ALERT", "Idle");
        Assert.Equal(new[] { "0:ALERT" }, Deliver(events, new Dictionary<int, string> { [0] = "Idle" }));
    }

    [Fact]
    public void An_event_is_left_out_when_the_machine_is_no_longer_in_its_state() {
        var events = new KeptEvents();
        events.Keep(0, "ALERT", "Idle");
        Assert.Empty(Deliver(events, new Dictionary<int, string> { [0] = "Distance Fly" }));
    }

    [Fact]
    public void A_state_change_reported_by_the_host_drops_the_events_of_that_machine_only() {
        var events = new KeptEvents();
        events.Keep(0, "ALERT", "Idle");
        events.Keep(1, "WAKE", "Sleep");
        events.Forget(0);
        Assert.Equal(new[] { "1:WAKE" },
            Deliver(events, new Dictionary<int, string> { [0] = "Idle", [1] = "Sleep" }));
    }

    [Fact]
    public void The_state_is_read_again_before_each_event() {
        var events = new KeptEvents();
        events.Keep(0, "ALERT", "Idle");
        events.Keep(0, "ALERT", "Idle");
        Assert.Equal(new[] { "0:ALERT" }, Deliver(events, new Dictionary<int, string> { [0] = "Idle" }));
    }

    [Fact]
    public void Delivering_empties_the_queue() {
        var events = new KeptEvents();
        events.Keep(0, "ALERT", "Idle");
        Deliver(events, new Dictionary<int, string> { [0] = "Idle" });
        Assert.Equal(0, events.Count);
    }
}
