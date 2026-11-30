using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HutongGames.PlayMaker;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Finds a state entered again at a change of scene host that no action left to run can end.
/// </summary>
internal static class HandoverExits {
    /// <summary>
    /// The event of a left-out action that leads out of the state, when none of the actions that run again raises any
    /// of the state's ways out; otherwise null.
    /// </summary>
    public static FsmEvent Stranded(FsmState state, IEnumerable<FsmStateAction> run, IEnumerable<FsmStateAction> leftOut) {
        var exits = new HashSet<string>(state.Transitions.Select(transition => transition.EventName));
        if (exits.Count == 0 || run.SelectMany(Raised).Any(raised => exits.Contains(raised.Event.Name))) return null;
        return HandoverExitChoice.Choose(leftOut.SelectMany(Raised)
            .Where(raised => exits.Contains(raised.Event.Name))
            .Select(raised => (raised.Field, raised.Event)));
    }

    /// <summary>
    /// Whether the state has already done what it does and only waits, so entering it again must not run its actions.
    /// An event named in text, as sending an event by name to the machine itself, counts as raised too.
    /// </summary>
    public static bool Settled(FsmState state) => HandoverSettled.IsSettled(
        state.Transitions.Select(transition => (transition.EventName, !string.IsNullOrEmpty(transition.ToState))),
        state.Actions.SelectMany(action => Raised(action).Select(raised => raised.Event.Name).Concat(Named(action))));

    /// <summary>The texts an action holds, which may name events it sends.</summary>
    private static IEnumerable<string> Named(FsmStateAction action) {
        foreach (var field in action.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public)) {
            if (field.FieldType == typeof(FsmString) && field.GetValue(action) is FsmString text) yield return text.Value;
            else if (field.FieldType == typeof(string) && field.GetValue(action) is string plain) yield return plain;
        }
    }

    /// <summary>Every event an action can raise, with the name of the field that holds it.</summary>
    private static IEnumerable<(string Field, FsmEvent Event)> Raised(FsmStateAction action) {
        foreach (var field in action.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public)) {
            if (field.FieldType == typeof(FsmEvent)) {
                if (field.GetValue(action) is FsmEvent raised) yield return (field.Name, raised);
            } else if (field.FieldType == typeof(FsmEvent[]) && field.GetValue(action) is FsmEvent[] many) {
                foreach (var raised in many.Where(raised => raised != null)) yield return (field.Name, raised);
            }
        }
    }
}
