using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// The parts an object of an entity took out of its own body, such as the cover and the ground a Gulka sets apart
/// when it starts, or the attack range of a Moss Charger.
/// </summary>
/// <remarks>
/// A part taken out of the body no longer follows the body's switch. Both the original and the replica take their
/// parts out, the replica when its machines are prepared and the original when it starts, so each copy showed the
/// parts of both: a second cover over every Gulka on the scene host, and the parts of an original no longer run left
/// in the room on the player who handed it over. Only the parts of the object that stands in for the entity on this
/// copy are shown.
/// </remarks>
internal sealed class LooseParts {
    private readonly Transform _body;
    private readonly HashSet<Transform> _declared;
    private readonly HashSet<GameObject> _hidden = new HashSet<GameObject>();

    /// <summary>Remembers the body's parts as the room declared them, before any machine takes one out.</summary>
    public LooseParts(GameObject body) {
        _body = body.transform;
        _declared = new HashSet<Transform>(body.GetComponentsInChildren<Transform>(true).Where(part => part != _body));
    }

    /// <summary>Shows or hides the parts the body took out of itself; a part hidden here is shown again later.</summary>
    /// <remarks>
    /// Only what this class hid is shown again, so a part the game itself switched off stays off. A part that is an
    /// entity of its own, such as Hornet's needle, is handed over by its own entity and left alone, and a part inside
    /// another loose part follows that one.
    /// <para>
    /// The parts keep their machines' states while off. PlayMaker otherwise enters a machine's first state again when
    /// its object comes back on, and the first state of a part usually stores the body it came from: Gulka's alert
    /// range, already detached, found no parent the second time and never woke the Gulka again.
    /// </para>
    /// </remarks>
    public void Show(bool shown, string entity) {
        if (_body == null) return;
        foreach (var part in _declared) {
            if (part == null || part.IsChildOf(_body) || (part.parent != null && _declared.Contains(part.parent))) continue;
            var go = part.gameObject;
            if (RegisteredEntities.IsEntity(go)) continue;

            if (!shown && go.activeSelf) {
                MachineKeepingSwitch.SetActive(go, false);
                _hidden.Add(go);
                Logger.Debug($"  Loose part '{go.name}' of entity {entity} hidden with '{_body.name}'");
            } else if (shown && _hidden.Remove(go)) {
                MachineKeepingSwitch.SetActive(go, true);
                Logger.Debug($"  Loose part '{go.name}' of entity {entity} shown with '{_body.name}'");
            }
        }
    }
}
