using System;
using System.Collections.Generic;
using Hkmp.Game.Client.Entity.Action;
using Xunit;

namespace HKMP.Tests;

public class StateBoundActionsTests {
    private readonly List<string> _log = new List<string>();
    private readonly object _machine = new object();
    private readonly object _otherMachine = new object();

    private StateBoundActions Actions() => new StateBoundActions(_log.Add);

    [Fact]
    public void An_action_runs_every_frame_while_its_state_lasts() {
        var actions = Actions();
        var runs = 0;
        actions.Add(_machine, "Steam", "rate", end: null, everyFrame: () => runs++);

        actions.Tick();
        actions.StateChanged(_machine, "Steam");
        actions.Tick();

        Assert.Equal(2, runs);
        Assert.Equal(1, actions.Count);
    }

    [Fact]
    public void Leaving_the_state_ends_the_action() {
        var actions = Actions();
        var ended = false;
        actions.Add(_machine, "Steam", "rate", end: () => ended = true, everyFrame: () => { });

        actions.StateChanged(_machine, "Ready");

        Assert.True(ended);
        Assert.Equal(0, actions.Count);
    }

    [Fact]
    public void Another_machine_changing_state_leaves_the_action_running() {
        var actions = Actions();
        actions.Add(_machine, "Steam", "rate", end: null, everyFrame: () => { });

        actions.StateChanged(_otherMachine, "Ready");

        Assert.Equal(1, actions.Count);
    }

    // The machine of a replica taken over or destroyed reports no state again, so its actions would run forever.
    [Fact]
    public void A_machine_that_will_not_report_again_ends_its_actions() {
        var actions = Actions();
        var ended = 0;
        actions.Add(_machine, "Steam", "rate", end: () => ended++, everyFrame: () => { });
        actions.Add(_machine, "Steam", "speed", end: () => ended++);
        actions.Add(_otherMachine, "Steam", "rate", end: () => ended++);

        actions.EndAllOf(_machine, "this client took the entity over");

        Assert.Equal(2, ended);
        Assert.Equal(1, actions.Count);
        Assert.Contains(_log, line => line.Contains("this client took the entity over"));
    }

    // The corpse's particle rate went on writing to a destroyed particle system every frame.
    [Fact]
    public void An_action_whose_target_is_gone_ends_without_running() {
        var actions = Actions();
        var gone = false;
        var runs = 0;
        actions.Add(_machine, "Steam", "rate", end: null, everyFrame: () => runs++, targetGone: () => gone);

        actions.Tick();
        gone = true;
        actions.Tick();
        actions.Tick();

        Assert.Equal(1, runs);
        Assert.Equal(0, actions.Count);
        Assert.Contains(_log, line => line.Contains("its target is gone"));
    }

    [Fact]
    public void A_failing_action_ends_and_the_others_go_on() {
        var actions = Actions();
        var runs = 0;
        actions.Add(_machine, "Steam", "broken", end: null, everyFrame: () => throw new NullReferenceException("gone"));
        actions.Add(_machine, "Steam", "working", end: null, everyFrame: () => runs++);

        actions.Tick();
        actions.Tick();

        Assert.Equal(2, runs);
        Assert.Equal(1, actions.Count);
        Assert.Contains(_log, line => line.Contains("broken") && line.Contains("it failed"));
    }

    [Fact]
    public void An_end_that_fails_still_removes_the_action() {
        var actions = Actions();
        actions.Add(_machine, "Steam", "sound", end: () => throw new InvalidOperationException("stopped twice"));

        actions.StateChanged(_machine, "Ready");

        Assert.Equal(0, actions.Count);
        Assert.Contains(_log, line => line.Contains("ending it failed"));
    }
}
