using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class ReentryScopeTests {
    private sealed class State {
    }

    [Fact]
    public void The_entry_again_keeps_the_chosen_actions() {
        var highThrow = new State();
        var scope = new ReentryScope<State>(highThrow);
        scope.Entered(highThrow);
        Assert.False(scope.Ended);
    }

    // The Mantis Lords' Battle Sub went from 'High Throw' through 'Set Subs' and 'Choose Move' back into it in the
    // same frame; each pass found the state without the message that holds it, until PlayMaker switched it off.
    [Fact]
    public void The_next_state_entered_ends_the_entry_again() {
        var highThrow = new State();
        var scope = new ReentryScope<State>(highThrow);
        scope.Entered(highThrow);
        scope.Entered(new State());
        Assert.True(scope.Ended);
    }

    [Fact]
    public void Entering_the_same_state_once_more_is_ordinary_play() {
        var highThrow = new State();
        var scope = new ReentryScope<State>(highThrow);
        scope.Entered(highThrow);
        scope.Entered(highThrow);
        Assert.True(scope.Ended);
    }

    [Fact]
    public void Once_ended_the_entry_again_stays_ended() {
        var highThrow = new State();
        var scope = new ReentryScope<State>(highThrow);
        scope.Entered(highThrow);
        scope.Entered(new State());
        scope.Entered(highThrow);
        Assert.True(scope.Ended);
    }
}
