namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Chooses whether the original object is switched on when this client becomes its scene host.
/// </summary>
internal static class HandoverActivity {
    /// <summary>
    /// The previous host's last report is the truth, since the replica can be switched off on this copy alone, for
    /// example by an event of the host that was leaving. The replica's own state is used only when no report arrived.
    /// A replica dies only when the host announced the death, so a dead replica keeps the original off, even if the
    /// host left before reporting it inactive.
    /// </summary>
    /// <param name="reportedShown">Whether the previous host last showed the object, or null without a report.</param>
    /// <param name="reportedAlive">Whether the previous host last had the object alive, or null without a report.</param>
    /// <param name="replicaActive">Whether the replica is switched on.</param>
    /// <param name="replicaDead">Whether the replica died by the host's announcement.</param>
    public static bool OriginalActive(bool? reportedShown, bool? reportedAlive, bool replicaActive, bool replicaDead) {
        if (replicaDead) return false;
        if (reportedShown.HasValue && reportedAlive.HasValue) return reportedShown.Value && reportedAlive.Value;
        return replicaActive;
    }

    /// <summary>
    /// Whether the replica is drawn: every player sees what the scene host shows. Being inside another entity does not
    /// hide it, since what holds a body cannot be told apart from what only groups it: a False Knight's floor pieces,
    /// held by the machine that cracks and breaks them, vanished with their colliders on every player that was not the
    /// scene host, and the knights standing on that floor fell through it.
    /// </summary>
    /// <param name="shown">Whether the scene host shows the original.</param>
    /// <param name="alive">Whether the original is alive on the scene host.</param>
    public static bool ReplicaShown(bool shown, bool alive) => shown && alive;

    /// <summary>
    /// Whether a body stays inside its carrier after the handover. The carrier, such as an arena's summoner, runs on
    /// every player, and its release does not go back: a body this client's carrier already released stays free,
    /// even when the previous host still had it inside.
    /// </summary>
    /// <param name="reportedCarried">Whether the previous host last had the body inside its carrier.</param>
    /// <param name="carriedHere">Whether the body is still inside its carrier on this client.</param>
    public static bool StaysCarried(bool reportedCarried, bool carriedHere) => reportedCarried && carriedHere;

    /// <summary>
    /// Whether this client's carrier released a body the previous host still had inside its own carrier.
    /// </summary>
    /// <param name="reportedCarried">Whether the previous host last had the body inside its carrier.</param>
    /// <param name="carriedHere">Whether the body is still inside its carrier on this client.</param>
    public static bool ReleasedHere(bool reportedCarried, bool carriedHere) => reportedCarried && !carriedHere;

    /// <summary>
    /// Whether the body was last known inside its carrier: as the previous host last reported it, or, when this client
    /// takes the body back before any report arrives, as this client had it when it handed the body to the replica.
    /// </summary>
    /// <param name="reportedCarried">Whether the previous host last had the body inside its carrier, or null without a
    /// report.</param>
    /// <param name="carriedWhenHandedOver">Whether the body was inside its carrier here when this client last handed it
    /// to the replica.</param>
    public static bool LastKnownCarried(bool? reportedCarried, bool carriedWhenHandedOver) =>
        reportedCarried ?? carriedWhenHandedOver;
}
