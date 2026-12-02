namespace Hkmp.Game.Client.Lifts;

/// <summary>
/// Whether another player's body is placed on this game's lift or by its own position. The offset from the lift only
/// smooths the ride: placed on a lift that stands elsewhere here, such as one that did not follow the scene host, the
/// body would leave the place the player is in, so the body's own position stays the authority.
/// </summary>
internal static class LiftPlacement {
    /// <summary>
    /// The largest distance between the place on the lift and the body's own position at which a body starts riding.
    /// The two come from different players and with different delays, so they part by about the lift's speed times
    /// the difference of the delays.
    /// </summary>
    public const float StartDistance = 2.5f;

    /// <summary>
    /// The distance at which a riding body is let go. It is larger than <see cref="StartDistance"/>, so a distance
    /// near either limit does not switch the body back and forth.
    /// </summary>
    public const float StopDistance = 4f;

    /// <summary>
    /// Whether the body is placed on the lift, given whether it was, and the distance between the place on the lift
    /// and the body's own position.
    /// </summary>
    public static bool Rides(bool riding, float distance) => distance <= (riding ? StopDistance : StartDistance);
}
