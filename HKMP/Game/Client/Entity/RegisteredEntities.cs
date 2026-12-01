using System.Collections.Generic;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// The objects that belong to an entity right now: the original and the replica of every registered entity,
/// children of other entities included.
/// </summary>
/// <remarks>
/// The registry file only says which objects can become entities, and its lookup sees the top-level entries alone.
/// A child declared under another entry, such as Hornet's needle, is an entity all the same, and must be treated as
/// one: its actions are not sent as plain actions, its parent's body does not count it as an own child, and it is
/// not carried by its parent.
/// </remarks>
internal static class RegisteredEntities {
    private static readonly HashSet<GameObject> Objects = new HashSet<GameObject>();

    /// <summary>
    /// Whether each object asked about matched an entry of the registry, with the name and parent it had then.
    /// </summary>
    /// <remarks>
    /// The scene host asks this of every part of every body it publishes, each frame, and matching one object
    /// compares its name with every entry of the registry: a body of a few hundred parts, such as the infection
    /// spread over the Forgotten Crossroads, took most of a frame. A match depends on the object's name and parent,
    /// so it is looked up again when either changes.
    /// </remarks>
    private static readonly Dictionary<GameObject, RegistryMatch> RegistryMatches =
        new Dictionary<GameObject, RegistryMatch>();

    private readonly struct RegistryMatch {
        public readonly string Name;
        public readonly Transform Parent;
        public readonly bool Matches;

        public RegistryMatch(string name, Transform parent, bool matches) {
            Name = name;
            Parent = parent;
            Matches = matches;
        }
    }

    public static void Add(GameObject gameObject) {
        if (gameObject != null) {
            Objects.Add(gameObject);
        }
    }

    public static void Remove(GameObject gameObject) {
        if (gameObject != null) {
            Objects.Remove(gameObject);
        }
    }

    /// <summary>
    /// Whether the object is an entity: registered now, or matching a top-level entry of the registry, as an object
    /// spawned from a pool is before its registration completes.
    /// </summary>
    public static bool IsEntity(GameObject gameObject) =>
        gameObject != null && (Objects.Contains(gameObject) || MatchesRegistry(gameObject));

    /// <summary>Forgets what was matched in the room left behind, whose objects are gone.</summary>
    public static void ForgetRoom() => RegistryMatches.Clear();

    private static bool MatchesRegistry(GameObject gameObject) {
        var name = gameObject.name;
        var parent = gameObject.transform.parent;
        if (RegistryMatches.TryGetValue(gameObject, out var known) && known.Name == name && known.Parent == parent) {
            return known.Matches;
        }

        var matches = EntityRegistry.TryGetEntry(gameObject, out _);
        RegistryMatches[gameObject] = new RegistryMatch(name, parent, matches);
        return matches;
    }
}
