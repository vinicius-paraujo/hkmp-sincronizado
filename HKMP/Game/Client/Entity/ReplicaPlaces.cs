using System.Collections.Generic;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// The place in the room of each replica created outside the room's hierarchy, which is its original's place.
/// </summary>
/// <remarks>
/// Such a replica sits at the top of the scene, while its machines find objects of the room through the parent they
/// start in: False Knight finds his arena as his parent and tells it of his death through that reference. Without the
/// original's parent, the replica's machine knew no arena, and the death the host sent was counted by no arena on
/// this client, which kept its gates closed once this client hosted the room.
/// </remarks>
internal static class ReplicaPlaces {
    private static readonly Dictionary<GameObject, GameObject> OriginalOfReplica =
        new Dictionary<GameObject, GameObject>();

    public static void Add(GameObject replica, GameObject original) {
        if (replica != null && original != null) {
            OriginalOfReplica[replica] = original;
        }
    }

    public static void Remove(GameObject replica) {
        if (replica != null) {
            OriginalOfReplica.Remove(replica);
        }
    }

    /// <summary>
    /// The parent of the object in the room: its own parent, or, for a replica that has none, its original's parent.
    /// </summary>
    public static Transform ParentInRoom(GameObject gameObject) {
        var parent = gameObject.transform.parent;
        if (parent != null) {
            return parent;
        }

        return OriginalOfReplica.TryGetValue(gameObject, out var original) && original != null
            ? original.transform.parent
            : null;
    }
}
