using UnityEngine;

namespace Hkmp.Game.Client.Entity.Action;

/// <summary>
/// Where the game's SpawnObjectFromGlobalPool action places the object it spawns.
/// </summary>
internal static class SpawnPose {
    /// <summary>
    /// The position and rotation of the spawned object. With a spawn point, the offset is added to the point's
    /// position and the point's rotation is used unless the action gives its own. Without one, the offset is the
    /// position itself.
    /// </summary>
    /// <param name="point">The spawn point's position, or null without a spawn point.</param>
    /// <param name="pointEuler">The spawn point's rotation, read only with a spawn point.</param>
    /// <param name="offset">The action's position, or null when it has none.</param>
    /// <param name="rotation">The action's rotation, or null when it has none.</param>
    public static (Vector3 Position, Vector3 Euler) Of(Vector3? point, Vector3 pointEuler, Vector3? offset,
        Vector3? rotation) {
        if (point is { } origin) {
            var position = offset is { } shift
                ? new Vector3(origin.x + shift.x, origin.y + shift.y, origin.z + shift.z)
                : origin;
            return (position, rotation ?? pointEuler);
        }

        return (offset ?? new Vector3(0f, 0f, 0f), rotation ?? new Vector3(0f, 1f, 0f));
    }
}
