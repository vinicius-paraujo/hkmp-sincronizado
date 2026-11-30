namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Whether a machine of a local entity takes the previous host's state when this client takes the entity over.
/// </summary>
/// <remarks>
/// A machine that went on here is ahead of the previous host's last report, and taking it would send the machine back:
/// a summoner put back before its glide glides again from high up, and an arena's count of enemies goes back to the
/// pause before the wave. Only a machine still in its first state, as on a player who came in while the fight went on,
/// catches up, and only to a state the previous host reported and this machine is not already in.
/// </remarks>
internal static class HandoverCatchUp {
    /// <summary>Whether the machine takes the previous host's state and values.</summary>
    /// <param name="leftStartHere">Whether the machine ever left its first state on this client.</param>
    /// <param name="hostState">The state the previous host last reported, or null without a report.</param>
    /// <param name="ownState">The state the machine is in on this client.</param>
    public static bool Needed(bool leftStartHere, string hostState, string ownState) =>
        !leftStartHere && !string.IsNullOrEmpty(hostState) && hostState != ownState;
}
