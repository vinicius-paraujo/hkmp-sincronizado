namespace Hkmp.Game.Client.Entity;

/// <summary>Which object of an entity shows its loose parts on this copy.</summary>
internal static class LoosePartsRule {
    /// <summary>
    /// The original's parts on the scene host and while the original is kept on everywhere; otherwise the replica's,
    /// which follows the scene host. Before the scene host is known nothing changes.
    /// </summary>
    /// <returns>Whether the original's and the replica's parts are shown, or null to leave both as they are.</returns>
    public static (bool Original, bool Replica)? Shown(bool host, bool determined, bool keepsOriginalOn) {
        if (host) return (true, false);
        if (!determined) return null;
        return (keepsOriginalOn, true);
    }
}
