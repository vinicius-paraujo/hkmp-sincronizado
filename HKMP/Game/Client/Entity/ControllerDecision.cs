namespace Hkmp.Game.Client.Entity;

/// <summary>The decision of <see cref="ControllerRule"/>, apart from the objects it reads.</summary>
internal static class ControllerDecision {
    /// <summary>
    /// Whether an object is a controller: not an entity itself, with a machine of its own, and holding an entity as
    /// a direct child, as a summoner holds the enemy it releases.
    /// </summary>
    /// <remarks>
    /// Naming an entity in a variable is not enough. Gates, camera locks and music regions name the boss too, and as
    /// controllers they were entered again at every change of host although their own machine was already right,
    /// which made a closing gate close again and again. The name only chooses which machine of a holder travels.
    /// </remarks>
    public static bool IsController(bool isEntity, bool hasMachine, bool holdsEntity) =>
        !isEntity && hasMachine && holdsEntity;
}
