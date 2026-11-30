namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Whether a death taken on from the previous scene host still has to be counted by this client's own arena. Each
/// client runs its own arena, so the death counts once here, unless one of this client's two bodies of the enemy
/// already told the arena.
/// </summary>
internal static class ArenaDeathCount {
    /// <param name="hasArena">Whether the enemy belongs to an arena.</param>
    /// <param name="originalTold">Whether the original already told the arena of its death.</param>
    /// <param name="bodyTold">Whether a body of the enemy already died here by the game's own death, which told the arena.</param>
    public static bool Needed(bool hasArena, bool originalTold, bool bodyTold) =>
        hasArena && !originalTold && !bodyTold;
}
