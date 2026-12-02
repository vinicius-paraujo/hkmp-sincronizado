using UnityEngine;

namespace Hkmp.Game.Client.Lifts;

/// <summary>
/// Keeps another player's body on the lift it rides in this game. The lift here and that player's position arrive
/// from different players and with different delays, so placing the body by its own position made it drift along
/// the lift; placed by its offset from the lift, the body moves with the lift every frame.
/// </summary>
internal class LiftRider : MonoBehaviour {
    private Transform _lift;
    private Vector2 _offset;

    /// <summary>Whether the body is held on the given lift.</summary>
    public bool RidesOn(Transform lift) => _lift != null && _lift == lift;

    /// <summary>Holds the body at the given offset from the lift, from this frame on.</summary>
    public void Ride(Transform lift, Vector2 offset) {
        _lift = lift;
        _offset = offset;
        Follow();
    }

    /// <summary>Lets the body go, so its own position places it again.</summary>
    public void Leave() => _lift = null;

    private void LateUpdate() {
        // A lift that left the scene, or was destroyed by a change of host, leaves the body where it was.
        if (_lift == null) return;
        Follow();
    }

    private void Follow() {
        var lift = _lift.position;
        transform.position = new Vector3(lift.x + _offset.x, lift.y + _offset.y, transform.position.z);
    }
}
