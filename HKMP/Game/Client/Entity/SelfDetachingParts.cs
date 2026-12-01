using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Keeps the parts that take themselves out of a body where the room placed them, however late the body starts.
/// </summary>
/// <remarks>
/// Some parts leave their body by themselves as soon as it starts, such as a Soul Twister's roam range, and stay
/// where the body stood at that moment. The room starts every body at its place on the first scene host, but the
/// replica and the original of a player who entered later start only when they first stand in for the entity, in
/// the middle of the fight: the roam range was left wherever the Soul Twister had teleported to. A part placed by
/// its body's own machine, such as the Soul Twister's zero point, is the machine's choice and is left alone.
/// </remarks>
internal sealed class SelfDetachingParts {
    /// <summary>How long after its body first starts a part that leaves it counts as leaving at the start.</summary>
    private const float StartSeconds = 1f;

    private readonly Transform _body;
    private readonly Dictionary<Transform, Vector3> _places;
    private float? _startedAt;

    /// <summary>Remembers where each part that detaches itself stands, before the body starts.</summary>
    public SelfDetachingParts(GameObject body) {
        _body = body.transform;
        _places = body.GetComponentsInChildren<Transform>(true)
            .Where(part => part != _body && DetachesItself(part.gameObject))
            .ToDictionary(part => part, part => part.position);
    }

    /// <summary>
    /// Puts back each part that left the body during the body's first second on this client; called every frame,
    /// it does nothing more once that second is over.
    /// </summary>
    public void Settle(string entity) {
        if (_places.Count == 0 || _body == null || !_body.gameObject.activeInHierarchy) return;

        _startedAt ??= Time.time;
        foreach (var part in _places.Keys.ToList()) {
            if (part == null) {
                _places.Remove(part);
                continue;
            }

            if (part.IsChildOf(_body)) continue;
            part.position = _places[part];
            _places.Remove(part);
            Logger.Debug($"  Part '{part.name}' of entity {entity} left '{_body.name}' at its start, placed as the room placed it");
        }

        if (Time.time - _startedAt.Value > StartSeconds) _places.Clear();
    }

    /// <summary>Whether one of the object's own machines takes it out of its parent.</summary>
    private static bool DetachesItself(GameObject part) =>
        part.GetComponents<PlayMakerFSM>().Any(machine => machine.FsmStates.Any(state => state.Actions.Any(action =>
            action is SetParent detach && detach.parent.Value == null
            && detach.gameObject.OwnerOption == OwnerDefaultOption.UseOwner)));
}
