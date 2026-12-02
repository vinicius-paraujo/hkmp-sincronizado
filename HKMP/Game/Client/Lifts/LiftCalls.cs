using System.Collections.Generic;
using System.Linq;

namespace Hkmp.Game.Client.Lifts;

/// <summary>
/// Follows the contacts the players have with the lifts, to answer them as the game answers its own knight: a lift
/// reacts to the moment a body lands on it, not to the body staying there, and comes down for a body waiting under
/// it for as long as it waits. The scene host runs every lift, so it is the one that answers.
/// </summary>
internal sealed class LiftCalls {
    private readonly Dictionary<ushort, (ushort Lift, LiftContact Contact)> _contacts = new();

    /// <summary>
    /// Takes the contact a player has now, or null if its body meets no lift.
    /// </summary>
    /// <returns>Whether the player's body just landed on the lift.</returns>
    public bool Observe(ushort player, ushort? lift, LiftContact contact) {
        var had = _contacts.TryGetValue(player, out var before);
        if (!lift.HasValue) {
            _contacts.Remove(player);
            return false;
        }

        var now = (lift.Value, contact);
        _contacts[player] = now;
        if (contact != LiftContact.On || had && before == now) return false;
        // A body that waited under the lift is on it once the lift came down to it: it did not land on it.
        return !(had && before.Lift == lift.Value && before.Contact == LiftContact.Below);
    }

    /// <summary>The players waiting under the given lift.</summary>
    public IEnumerable<ushort> WaitingUnder(ushort lift) => _contacts
        .Where(entry => entry.Value.Lift == lift && entry.Value.Contact == LiftContact.Below)
        .Select(entry => entry.Key);

    /// <summary>Forgets a player, such as one that left the room.</summary>
    public void Forget(ushort player) => _contacts.Remove(player);

    /// <summary>Forgets every player, when this game changes room.</summary>
    public void Clear() => _contacts.Clear();
}
