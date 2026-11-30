using System.Collections.Generic;
using System.Linq;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Chooses, among the events that lead out of a stranded state, the one that ends it.
/// </summary>
/// <remarks>
/// An action can raise several events: an animation raises one at a marked frame and another at its end. The event
/// that ends what the action does is the one the previous host reached, so an event held in a field that names an
/// end comes first; otherwise the first one found.
/// </remarks>
internal static class HandoverExitChoice {
    private static readonly string[] EndWords = { "complete", "finish", "end", "done" };

    /// <summary>The chosen event, or default when there is none.</summary>
    /// <param name="candidates">Each event with the name of the action field that holds it.</param>
    public static TEvent Choose<TEvent>(IEnumerable<(string Field, TEvent Event)> candidates) {
        var list = candidates.ToList();
        foreach (var (field, raised) in list) {
            if (EndWords.Any(word => field.ToLowerInvariant().Contains(word))) return raised;
        }

        return list.Count > 0 ? list[0].Event : default;
    }
}
