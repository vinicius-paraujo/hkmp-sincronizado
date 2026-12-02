namespace Hkmp.Game.Client.Lifts;

/// <summary>
/// Whether a body stands on top of a lift, or waits for it in the shaft under it. The lifts carry the knight by their
/// collider alone, without making him their child, so standing on one is told by the feet resting on its top edge.
/// </summary>
internal static class LiftSupport {
    /// <summary>
    /// How far the feet may be from the lift's top and still rest on it. The game keeps the knight a hair above a
    /// floor, and a moving lift pushes him a little into it before the physics step lifts him out.
    /// </summary>
    public const float Tolerance = 0.25f;

    /// <summary>
    /// How far under the top of the lift's bottom stop the feet may be and still wait for it: the floor of the shaft
    /// lies a little under the lift's top when the lift is down.
    /// </summary>
    public const float BelowDepth = 1.5f;

    /// <summary>
    /// Whether a body with the given horizontal span and feet height rests on a lift with the given span and top.
    /// </summary>
    public static bool Supports(
        float bodyLeft, float bodyRight, float feet,
        float liftLeft, float liftRight, float liftTop
    ) => Overlaps(bodyLeft, bodyRight, liftLeft, liftRight) && System.Math.Abs(feet - liftTop) <= Tolerance;

    /// <summary>
    /// Whether a body with the given horizontal span and feet height stands where the lift stops at the bottom, while
    /// the lift is elsewhere.
    /// </summary>
    /// <param name="stopTop">The height the lift's top has at its bottom stop.</param>
    public static bool WaitsBelow(
        float bodyLeft, float bodyRight, float feet,
        float liftLeft, float liftRight, float stopTop
    ) => Overlaps(bodyLeft, bodyRight, liftLeft, liftRight) && feet <= stopTop + Tolerance && feet >= stopTop - BelowDepth;

    private static bool Overlaps(float bodyLeft, float bodyRight, float liftLeft, float liftRight) =>
        bodyRight > liftLeft && bodyLeft < liftRight;
}
