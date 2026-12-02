namespace Hkmp.Game.Client.Lifts;

/// <summary>
/// How a player's body meets a lift.
/// </summary>
internal enum LiftContact : byte {
    /// <summary>The body stands on the lift.</summary>
    On = 0,

    /// <summary>
    /// The body stands in the shaft under the lift, where the lift stops at the bottom: the player waits for it.
    /// </summary>
    Below = 1,
}
