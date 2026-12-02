using Hkmp.Game.Client.Lifts;
using Hkmp.Math;
using Hkmp.Networking.Packet;
using Hkmp.Networking.Packet.Data;
using Xunit;

namespace HKMP.Tests;

/// <summary>
/// A player on a lift is placed by the offset from the lift, so the others keep the body on their own copy of it, and
/// the scene host's lifts answer every player as the game answers its own knight.
/// </summary>
public class LiftRideTests {
    private static PlayerUpdate RoundTrip(PlayerUpdate sent) {
        var written = new Packet();
        sent.WriteData(written);
        var read = new PlayerUpdate();
        read.ReadData(new Packet(written.ToArray()));
        return read;
    }

    [Fact]
    public void A_position_on_a_lift_carries_the_lift_and_the_offset() {
        var sent = new PlayerUpdate {
            Id = 3, Position = new Vector2(40f, 12.5f), LiftId = 17, LiftContact = LiftContact.Below,
            LiftOffset = new Vector2(-0.75f, 1.6f)
        };
        sent.UpdateTypes.Add(PlayerUpdateType.Position);
        sent.UpdateTypes.Add(PlayerUpdateType.Lift);

        var read = RoundTrip(sent);

        Assert.Contains(PlayerUpdateType.Lift, read.UpdateTypes);
        Assert.Equal((ushort) 17, read.LiftId);
        Assert.Equal(LiftContact.Below, read.LiftContact);
        Assert.Equal(new Vector2(-0.75f, 1.6f), read.LiftOffset);
        Assert.Equal(new Vector2(40f, 12.5f), read.Position);
    }

    [Fact]
    public void A_position_off_lifts_carries_no_lift() {
        var sent = new PlayerUpdate { Id = 3, Position = new Vector2(1f, 2f), Scale = true };
        sent.UpdateTypes.Add(PlayerUpdateType.Position);
        sent.UpdateTypes.Add(PlayerUpdateType.Scale);

        var read = RoundTrip(sent);

        Assert.DoesNotContain(PlayerUpdateType.Lift, read.UpdateTypes);
        Assert.True(read.Scale);
    }

    [Theory]
    [InlineData(10f, 11f, 5.05f, true)]   // feet a hair above the top
    [InlineData(10f, 11f, 4.85f, true)]   // pushed a little into it by the lift
    [InlineData(10f, 11f, 6f, false)]     // jumping above it
    [InlineData(10f, 11f, 3f, false)]     // under it
    [InlineData(14f, 15f, 5f, false)]     // beside it
    [InlineData(12.5f, 13.5f, 5f, true)]  // half over the edge
    public void A_body_rests_on_a_lift_only_with_its_feet_on_the_top(float left, float right, float feet, bool rests) {
        Assert.Equal(rests, LiftSupport.Supports(left, right, feet, liftLeft: 9f, liftRight: 13f, liftTop: 5f));
    }

    [Theory]
    [InlineData(10f, 11f, 4.9f, true)]   // on the floor of the shaft, a little under the stop
    [InlineData(10f, 11f, 5.2f, true)]   // at the height of the stop
    [InlineData(10f, 11f, 3.2f, false)]  // deeper than a floor of the shaft
    [InlineData(10f, 11f, 6f, false)]    // jumping
    [InlineData(14f, 15f, 5f, false)]    // beside the shaft
    public void A_body_waits_for_a_lift_only_where_the_lift_stops(float left, float right, float feet, bool waits) {
        Assert.Equal(waits, LiftSupport.WaitsBelow(left, right, feet, liftLeft: 9f, liftRight: 13f, stopTop: 5f));
    }

    [Fact]
    public void Landing_on_a_lift_calls_it_once() {
        var calls = new LiftCalls();

        Assert.True(calls.Observe(1, 4, LiftContact.On));
        Assert.False(calls.Observe(1, 4, LiftContact.On));
    }

    [Fact]
    public void Landing_again_after_a_jump_calls_it_again() {
        var calls = new LiftCalls();
        calls.Observe(1, 4, LiftContact.On);

        calls.Observe(1, null, LiftContact.On);

        Assert.True(calls.Observe(1, 4, LiftContact.On));
    }

    [Fact]
    public void A_lift_that_came_down_to_a_waiting_body_is_not_landed_on() {
        var calls = new LiftCalls();
        calls.Observe(1, 4, LiftContact.Below);

        Assert.False(calls.Observe(1, 4, LiftContact.On));
    }

    [Fact]
    public void A_body_waits_under_a_lift_until_it_leaves_or_the_lift_comes() {
        var calls = new LiftCalls();
        calls.Observe(1, 4, LiftContact.Below);
        calls.Observe(2, 4, LiftContact.On);

        Assert.Equal(new ushort[] { 1 }, calls.WaitingUnder(4));
        calls.Observe(1, 4, LiftContact.On);
        Assert.Empty(calls.WaitingUnder(4));
    }

    [Fact]
    public void A_player_that_left_the_room_waits_no_more() {
        var calls = new LiftCalls();
        calls.Observe(1, 4, LiftContact.Below);

        calls.Forget(1);

        Assert.Empty(calls.WaitingUnder(4));
    }

    [Theory]
    [InlineData(true, new[] { 10f }, true)]          // alone downstairs: the lift comes down, as in the game
    [InlineData(true, new[] { 20f }, false)]         // alone upstairs: it stays
    [InlineData(true, new[] { 20f, 10f }, false)]    // one on each floor: it stays where somebody is
    [InlineData(false, new[] { 20f, 21f }, true)]    // everybody upstairs: the lift at the bottom goes up
    [InlineData(false, new[] { 20f, 6f }, false)]    // somebody still downstairs: it stays
    [InlineData(true, new float[0], false)]          // nobody: it stays
    public void A_resting_lift_leaves_a_floor_only_once_nobody_is_on_it(bool atTop, float[] heights, bool leaves) {
        Assert.Equal(leaves, LiftFloors.Leaves(atTop, split: 17.33f, heights));
    }

    [Theory]
    [InlineData(false, 1f, true)]
    [InlineData(false, 3f, false)]   // too far to start riding: the lift here is elsewhere
    [InlineData(true, 3f, true)]     // near the limit while riding: it keeps riding
    [InlineData(true, 14f, false)]   // the lift here stopped at the other floor
    public void A_body_rides_only_a_lift_that_agrees_with_its_position(bool riding, float distance, bool rides) {
        Assert.Equal(rides, LiftPlacement.Rides(riding, distance));
    }
}
