using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class FsmStateIndexTests {
    [Fact]
    public void A_machine_with_no_active_state_sends_the_reserved_value() =>
        Assert.Equal(FsmStateIndex.NoState, FsmStateIndex.Encode(-1));

    [Fact]
    public void An_active_state_sends_its_index() =>
        Assert.Equal((byte) 4, FsmStateIndex.Encode(4));

    [Fact]
    public void The_reserved_value_never_names_a_state() =>
        Assert.False(FsmStateIndex.Names(FsmStateIndex.NoState, 300));

    [Fact]
    public void An_index_inside_the_machine_names_a_state_and_one_outside_does_not() {
        Assert.True(FsmStateIndex.Names(3, 4));
        Assert.False(FsmStateIndex.Names(4, 4));
    }
}
