using System.Collections.Generic;
using System.Linq;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Whether a state entered again at a change of scene host has already done what it does, and only waits.
/// </summary>
/// <remarks>
/// Such a state, as a gate that closed or a removal that already sent its event, ran its actions once when the game
/// entered it and now waits for an event from elsewhere, or for nothing at all. None of its own actions can lead out
/// of it. Running those actions again repeats what happened once: the gate closes again, the removal kills again.
/// The state is entered without them, as the previous host has it.
/// </remarks>
internal static class HandoverSettled {
    /// <summary>Whether no event the state's own actions raise leads to another state.</summary>
    /// <param name="exits">Each way out of the state: its event and whether it leads to a state.</param>
    /// <param name="raised">The events the state's actions can raise.</param>
    public static bool IsSettled(IEnumerable<(string Event, bool LeadsSomewhere)> exits, IEnumerable<string> raised) {
        var own = new HashSet<string>(raised.Where(name => !string.IsNullOrEmpty(name)));
        return !exits.Any(exit => exit.LeadsSomewhere && own.Contains(exit.Event));
    }
}
