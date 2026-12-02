using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Hkmp.Game.Client.Lifts;

/// <summary>
/// A lift of the room: its entity ID and the two objects of its entity, of which only one is active. The host object
/// runs the lift's machine while this game runs the room; the client object follows the scene host otherwise.
/// </summary>
internal readonly struct RoomLift {
    public RoomLift(ushort id, GameObject host, GameObject client) {
        Id = id;
        Host = host;
        Client = client;
    }

    public ushort Id { get; }
    public GameObject Host { get; }
    public GameObject Client { get; }

    /// <summary>The object this game shows, or null if neither is active, as while the room loads.</summary>
    public GameObject Shown =>
        Host != null && Host.activeInHierarchy ? Host : Client != null && Client.activeInHierarchy ? Client : null;
}

/// <summary>
/// The lifts of the room as every player uses them. The scene host runs the lifts, so the lifts answer every player
/// there: the ones this game's knight lands on or waits under, the ones the other players report, and the rule that a
/// resting lift goes to the floor where the players are. Every game tells which lift its knight stands on, so the
/// others can keep that body on the lift.
/// </summary>
internal sealed class RoomLifts {
    /// <summary>The key of this game's knight among the players whose contacts are followed.</summary>
    private const ushort ThisKnight = ushort.MaxValue;

    private readonly Func<IEnumerable<RoomLift>> _lifts;
    private readonly Func<bool> _runsRoom;
    private readonly LiftCalls _calls = new();

    /// <param name="lifts">The lifts of the room.</param>
    /// <param name="runsRoom">Whether this game is the scene host, which runs the lifts.</param>
    public RoomLifts(Func<IEnumerable<RoomLift>> lifts, Func<bool> runsRoom) {
        _lifts = lifts;
        _runsRoom = runsRoom;
    }

    /// <summary>
    /// The lift the given body stands on or waits under, and the body's offset from the lift. Every game names a lift
    /// by the same entity ID, so the offset places the body on the same lift in another game.
    /// </summary>
    public bool Find(Collider2D body, out ushort id, out Vector2 offset, out LiftContact contact) {
        var bounds = body.bounds;
        foreach (var lift in _lifts()) {
            var shown = lift.Shown;
            if (shown == null) continue;
            foreach (var top in Tops(shown)) {
                if (!LiftSupport.Supports(bounds.min.x, bounds.max.x, bounds.min.y, top.min.x, top.max.x, top.max.y)) continue;
                return Found(lift, shown, body, LiftContact.On, out id, out offset, out contact);
            }
        }

        // Only once no lift carries the body: a body on a lift may also stand over another lift's bottom stop.
        foreach (var lift in _lifts()) {
            var shown = lift.Shown;
            var machine = LiftMachine.Of(lift.Host);
            if (shown == null || machine == null) continue;
            var drop = shown.transform.position.y - machine.BottomY;
            if (drop < 1f) continue;
            foreach (var top in Tops(shown)) {
                if (!LiftSupport.WaitsBelow(bounds.min.x, bounds.max.x, bounds.min.y, top.min.x, top.max.x, top.max.y - drop)) continue;
                return Found(lift, shown, body, LiftContact.Below, out id, out offset, out contact);
            }
        }

        id = 0;
        offset = Vector2.zero;
        contact = LiftContact.On;
        return false;
    }

    private static bool Found(RoomLift lift, GameObject shown, Collider2D body, LiftContact how, out ushort id,
        out Vector2 offset, out LiftContact contact) {
        id = lift.Id;
        offset = body.transform.position - shown.transform.position;
        contact = how;
        return true;
    }

    private static IEnumerable<Bounds> Tops(GameObject lift) => lift.GetComponentsInChildren<Collider2D>()
        .Where(collider => !collider.isTrigger && collider.enabled)
        .Select(collider => collider.bounds);

    /// <summary>The lift with the given entity ID as this game shows it, or null if the room shows no such lift.</summary>
    public Transform Shown(ushort id) => _lifts().Where(lift => lift.Id == id).Select(lift => lift.Shown).FirstOrDefault()?.transform;

    /// <summary>
    /// Runs the lifts for this frame: finds what this game's knight stands on, answers its call where this game runs
    /// the lifts, and sends a resting lift to the floor where the players are.
    /// </summary>
    /// <param name="knight">The collider of this game's knight.</param>
    /// <param name="otherHeights">The heights of the other players in the room.</param>
    /// <returns>Whether the knight stands on or under a lift.</returns>
    public bool Update(Collider2D knight, IEnumerable<float> otherHeights, out ushort id, out Vector2 offset,
        out LiftContact contact) {
        var found = Find(knight, out id, out offset, out contact);
        // The game itself answers this knight landing on a lift; waiting under one is answered below, as for the others.
        _calls.Observe(ThisKnight, found ? id : (ushort?) null, contact);

        var heights = otherHeights.Append(knight.transform.position.y).ToList();
        foreach (var lift in _lifts()) {
            var shown = lift.Shown;
            if (shown == null) continue;
            var runsHere = _runsRoom() && shown == lift.Host;
            var machine = runsHere ? LiftMachine.Of(lift.Host) : null;
            if (machine == null) continue;

            machine.StopFollowingTheKnight();

            if (machine.AtTop) {
                if (_calls.WaitingUnder(lift.Id).Any()) {
                    machine.SendOff();
                    continue;
                }
            }

            if (machine.Resting && LiftFloors.Leaves(machine.AtTop, machine.Split, heights)) {
                machine.SendOff();
            }
        }

        return found;
    }

    /// <summary>
    /// Takes the contact another player reports with a lift, or null if its body meets none. Where this game runs the
    /// lifts, a body landing on a resting lift sends it off, as the game does for its own knight.
    /// </summary>
    public void Answer(ushort player, ushort? liftId, LiftContact contact) {
        if (!_calls.Observe(player, liftId, contact) || !liftId.HasValue || !_runsRoom()) return;

        var lift = _lifts().FirstOrDefault(candidate => candidate.Id == liftId.Value);
        var machine = lift.Shown != null && lift.Shown == lift.Host ? LiftMachine.Of(lift.Host) : null;
        if (machine != null && machine.Resting) machine.SendOff();
    }

    /// <summary>Forgets a player that left the room.</summary>
    public void Forget(ushort player) => _calls.Forget(player);

    /// <summary>Forgets everything of the room, when this game changes room.</summary>
    public void Clear() {
        _calls.Clear();
    }
}
