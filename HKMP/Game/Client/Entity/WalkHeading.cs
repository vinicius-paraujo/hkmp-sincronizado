namespace Hkmp.Game.Client.Entity;

/// <summary>
/// The heading the game's surface walkers take from their pose, worked out as their own Start does.
/// </summary>
/// <remarks>
/// A walker chooses its heading once, when it starts, and keeps it in fields its turns update. Another player's
/// copy of the walker made its own turns while it hosted the room, so the heading this client kept no longer fits
/// the pose the body was handed over in; it is read from that pose again.
/// </remarks>
internal static class WalkHeading {
    /// <summary>The directions of a Tiktik, in the order of the game's own enumeration.</summary>
    public enum ClimberDirection {
        Right,
        Down,
        Left,
        Up
    }

    /// <summary>The surfaces of a Crawler, in the order of the game's own enumeration.</summary>
    public enum CrawlerSurface {
        Floor,
        Roof,
        Wall
    }

    /// <summary>Whether a Tiktik goes round its surface clockwise, from the sign of its scale.</summary>
    public static bool ClimberClockwise(float scaleX, bool startRight) {
        var sign = scaleX < 0f ? -1f : 1f;
        return (startRight ? sign : -sign) > 0f;
    }

    /// <summary>The direction a Tiktik walks in, from its rotation and the way it goes round.</summary>
    public static ClimberDirection ClimberDirectionOf(float rotation, bool clockwise) {
        var angle = Normalized(rotation);
        if (angle >= 45f && angle <= 135f) return clockwise ? ClimberDirection.Up : ClimberDirection.Down;
        if (angle >= 135f && angle <= 225f) return clockwise ? ClimberDirection.Left : ClimberDirection.Right;
        if (angle >= 225f && angle <= 315f) return clockwise ? ClimberDirection.Down : ClimberDirection.Up;
        return clockwise ? ClimberDirection.Right : ClimberDirection.Left;
    }

    /// <summary>
    /// The nearest quarter turn: a Tiktik handed over in the middle of a turn is left at the angle that turn reached,
    /// and walks only along a side.
    /// </summary>
    public static float NearestQuarterTurn(float rotation) {
        var quarters = (int) System.Math.Round(Normalized(rotation) / 90f) % 4;
        return quarters * 90f;
    }

    /// <summary>The surface a Crawler walks on, from its rotation and the sign of its vertical scale.</summary>
    public static CrawlerSurface CrawlerSurfaceOf(float rotation, float scaleY) {
        var angle = Normalized(rotation);
        if (angle >= 45f && angle <= 135f || angle >= 225f && angle <= 315f) return CrawlerSurface.Wall;
        var upright = scaleY > 0f;
        if (angle >= 135f && angle <= 225f) return upright ? CrawlerSurface.Roof : CrawlerSurface.Floor;
        return upright ? CrawlerSurface.Floor : CrawlerSurface.Roof;
    }

    /// <summary>The velocity a Crawler walks at, from its rotation, its horizontal scale and its speed.</summary>
    public static (float X, float Y) CrawlerVelocity(float rotation, float scaleX, float speed) {
        var angle = Normalized(rotation);
        var sign = scaleX < 0f ? -1f : 1f;
        if (angle >= 45f && angle <= 135f) return (0f, -sign * speed);
        if (angle >= 135f && angle <= 225f) return (sign * speed, 0f);
        if (angle >= 225f && angle <= 315f) return (0f, sign * speed);
        return (-sign * speed, 0f);
    }

    private static float Normalized(float rotation) {
        var angle = rotation % 360f;
        return angle < 0f ? angle + 360f : angle;
    }
}
