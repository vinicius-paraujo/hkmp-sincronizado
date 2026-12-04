namespace Hkmp.Game.Client;

/// <summary>
/// Decides whether another player's body counts as being inside an enemy's alert range.
/// </summary>
/// <remarks>
/// The game's alert ranges learn about the knight only through trigger contacts, and a contact needs a rigidbody on
/// one of the two sides. Neither the ranges nor the bodies of other players carry one, so on the scene host only its
/// own knight ever enters a range. The body is tested by overlap instead, under the same conditions a contact would
/// have: it must be present, solid and on a layer the range collides with.
/// </remarks>
internal static class AlertReachRule {
    /// <summary>Whether the body counts as inside the range.</summary>
    /// <param name="bodyActive">Whether the body's object is active in the scene.</param>
    /// <param name="colliderEnabled">Whether the body's collider is enabled.</param>
    /// <param name="layersCollide">Whether the physics settings let the range's layer meet the body's layer.</param>
    /// <param name="overlaps">Whether the body's collider overlaps one of the range's colliders.</param>
    public static bool Counts(bool bodyActive, bool colliderEnabled, bool layersCollide, bool overlaps) {
        return bodyActive && colliderEnabled && layersCollide && overlaps;
    }
}
