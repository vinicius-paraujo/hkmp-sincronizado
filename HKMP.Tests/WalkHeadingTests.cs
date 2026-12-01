using Hkmp.Game.Client.Entity;
using Xunit;
using static Hkmp.Game.Client.Entity.WalkHeading;

namespace HKMP.Tests;

public class WalkHeadingTests {
    [Theory]
    [InlineData(1f, true, true)]
    [InlineData(-1f, true, false)]
    [InlineData(1f, false, false)]
    [InlineData(-1f, false, true)]
    public void A_Tiktik_goes_round_clockwise_as_its_scale_and_start_say(float scaleX, bool startRight, bool clockwise) {
        Assert.Equal(clockwise, ClimberClockwise(scaleX, startRight));
    }

    [Theory]
    [InlineData(0f, true, (int) ClimberDirection.Right)]
    [InlineData(90f, true, (int) ClimberDirection.Up)]
    [InlineData(180f, true, (int) ClimberDirection.Left)]
    [InlineData(270f, true, (int) ClimberDirection.Down)]
    [InlineData(0f, false, (int) ClimberDirection.Left)]
    [InlineData(90f, false, (int) ClimberDirection.Down)]
    [InlineData(180f, false, (int) ClimberDirection.Right)]
    [InlineData(270f, false, (int) ClimberDirection.Up)]
    [InlineData(-90f, true, (int) ClimberDirection.Down)]
    public void A_Tiktik_walks_along_the_side_its_rotation_puts_it_on(float rotation, bool clockwise, int direction) {
        Assert.Equal((ClimberDirection) direction, ClimberDirectionOf(rotation, clockwise));
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(44f, 0f)]
    [InlineData(46f, 90f)]
    [InlineData(200f, 180f)]
    [InlineData(350f, 0f)]
    [InlineData(-80f, 270f)]
    public void A_Tiktik_handed_over_in_a_turn_is_set_on_the_nearest_side(float rotation, float side) {
        Assert.Equal(side, NearestQuarterTurn(rotation));
    }

    [Theory]
    [InlineData(0f, 1f, (int) CrawlerSurface.Floor)]
    [InlineData(0f, -1f, (int) CrawlerSurface.Roof)]
    [InlineData(180f, 1f, (int) CrawlerSurface.Roof)]
    [InlineData(180f, -1f, (int) CrawlerSurface.Floor)]
    [InlineData(90f, 1f, (int) CrawlerSurface.Wall)]
    [InlineData(270f, -1f, (int) CrawlerSurface.Wall)]
    public void A_Crawler_walks_on_the_surface_its_rotation_and_scale_say(float rotation, float scaleY, int surface) {
        Assert.Equal((CrawlerSurface) surface, CrawlerSurfaceOf(rotation, scaleY));
    }

    [Theory]
    [InlineData(0f, 1f, -2f, 0f)]
    [InlineData(0f, -1f, 2f, 0f)]
    [InlineData(180f, 1f, 2f, 0f)]
    [InlineData(90f, 1f, 0f, -2f)]
    [InlineData(270f, 1f, 0f, 2f)]
    public void A_Crawler_turned_by_another_host_walks_the_way_it_now_faces(float rotation, float scaleX, float x, float y) {
        Assert.Equal((x, y), CrawlerVelocity(rotation, scaleX, 2f));
    }
}
