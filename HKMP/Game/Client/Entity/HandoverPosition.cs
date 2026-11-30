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
}
