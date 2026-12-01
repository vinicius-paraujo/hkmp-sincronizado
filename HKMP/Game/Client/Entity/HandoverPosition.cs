namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Chooses where the original object of an entity is placed when this client becomes its scene host.
/// </summary>
internal static class HandoverPosition {
    /// <summary>
    /// The client object is a dynamic body with gravity that the previous host only corrects when its own
    /// object moves. A boss that waits hidden and still, as in an introduction, sends no position at all, so
    /// its client copy falls out of the room meanwhile. The last position the previous host sent is the
    /// authoritative one; without any, the previous host never moved the object from where the room placed it.
    /// The original object here cannot be trusted either: it may also have been simulated while inactive for AI.
    /// </summary>
    public static T Choose<T>(bool received, T lastReceived, T initial) => received ? lastReceived : initial;

    /// <summary>Where the original is placed, given whether this client's carrier already released it.</summary>
    /// <remarks>
    /// A carrier, such as an arena's summoner, runs on every player and releases its body at its own moment on each.
    /// When the previous host still carried the body, the position it sent is inside the carrier, often outside the
    /// room, while this client's carrier already placed the body where it is released. That placement holds.
    /// </remarks>
    /// <param name="received">Whether the previous host sent any position.</param>
    /// <param name="lastReceived">The last position the previous host sent.</param>
    /// <param name="initial">Where the room placed the original.</param>
    /// <param name="releasedHere">Whether this client's carrier released the body the previous host still carried.</param>
    /// <param name="current">Where the original is on this client.</param>
    public static T Choose<T>(bool received, T lastReceived, T initial, bool releasedHere, T current) =>
        releasedHere ? current : Choose(received, lastReceived, initial);

    /// <summary>Distance below which the original counts as not moved, to ignore rounding.</summary>
    private const float MoveTolerance = 0.01f;

    /// <summary>
    /// Whether something on this client moved the original while the replica stood in for it.
    /// </summary>
    /// <remarks>
    /// The original is switched off while the replica follows the scene host, so only this client's own machines
    /// can move it then, such as an arena that runs on every player and brings its next wave in from outside the
    /// room. The previous host's last position can predate that wave by a few frames, and would put the enemy back
    /// outside the room, where no player reaches it; the arena's placement holds instead.
    /// </remarks>
    /// <param name="handedOver">Whether this client handed the body to the replica before, so it knows where it left it.</param>
    /// <param name="distance">How far the original is from where this client left it.</param>
    /// <param name="keptOn">Whether the original stays on and simulated while the replica follows the host.</param>
    /// <param name="carriedHere">Whether the original is still inside its carrier on this client. It then only
    /// followed the carrier, which a handover can place where the previous host had it: a summoner gliding in moved
    /// the enemy still inside it, and the enemy, released meanwhile on the previous host, stayed at the place it had
    /// inside the summoner, outside the room.</param>
    public static bool MovedHere(bool handedOver, float distance, bool keptOn, bool carriedHere) =>
        handedOver && !keptOn && !carriedHere && distance > MoveTolerance;
}
