using System;
using System.Collections.Generic;

namespace Hkmp.Game.Client.Entity.Action;

/// <summary>
/// Actions a replica runs for as long as its machine stays in one state, such as a particle rate set every frame or a
/// sound that plays while the state lasts.
/// </summary>
/// <remarks>
/// Such an action ends when the host reports another state, and also when that report can no longer come: the replica
/// stops following, as when this client takes the entity over, or the entity is destroyed with its room. An action
/// whose target is gone ends too, and so does one that fails. One left running on a destroyed target failed every
/// frame and, in the same frame, kept every later update of the client from running.
/// </remarks>
internal sealed class StateBoundActions {
    private sealed class Entry {
        public object Machine;
        public string State;
        public string Name;
        public System.Action EveryFrame;
        public Func<bool> TargetGone;
        public System.Action End;
    }

    private readonly List<Entry> _entries = new List<Entry>();

    /// <summary>Where it is told why an action ended.</summary>
    private readonly System.Action<string> _log;

    public StateBoundActions(System.Action<string> log) {
        _log = log;
    }

    /// <summary>How many actions are running.</summary>
    public int Count => _entries.Count;

    /// <summary>Starts an action that lasts while the given machine stays in the given state.</summary>
    /// <param name="machine">The replica's machine running the action.</param>
    /// <param name="state">The state the action belongs to.</param>
    /// <param name="name">The action, for the log.</param>
    /// <param name="end">What ends the action, such as stopping its sound; it must allow for a target that is gone.</param>
    /// <param name="everyFrame">What the action does every frame, if anything.</param>
    /// <param name="targetGone">Whether the object the action works on no longer exists, if it works on one.</param>
    public void Add(object machine, string state, string name, System.Action end,
        System.Action everyFrame = null, Func<bool> targetGone = null) {
        _entries.Add(new Entry {
            Machine = machine, State = state, Name = name, End = end, EveryFrame = everyFrame, TargetGone = targetGone
        });
    }

    /// <summary>Ends the actions of the machine that belong to a state other than the one it is now in.</summary>
    public void StateChanged(object machine, string state) =>
        EndWhere(entry => entry.Machine == machine && entry.State != state, "the host left the state");

    /// <summary>Ends every action of the machine, which will not report another state.</summary>
    public void EndAllOf(object machine, string reason) => EndWhere(entry => entry.Machine == machine, reason);

    /// <summary>Runs the actions that work every frame, ending those whose target is gone or that fail.</summary>
    public void Tick() {
        for (var i = _entries.Count - 1; i >= 0; i--) {
            if (i >= _entries.Count) continue;

            var entry = _entries[i];
            string reason = null;
            try {
                if (entry.TargetGone != null && entry.TargetGone()) {
                    reason = "its target is gone";
                } else {
                    entry.EveryFrame?.Invoke();
                }
            } catch (Exception exception) {
                reason = $"it failed: {exception.GetType().Name}: {exception.Message}";
            }

            if (reason != null) {
                _entries.RemoveAt(i);
                End(entry, reason);
            }
        }
    }

    private void EndWhere(Predicate<Entry> matches, string reason) {
        for (var i = _entries.Count - 1; i >= 0; i--) {
            if (i >= _entries.Count || !matches(_entries[i])) continue;

            var entry = _entries[i];
            _entries.RemoveAt(i);
            End(entry, reason);
        }
    }

    private void End(Entry entry, string reason) {
        try {
            entry.End?.Invoke();
        } catch (Exception exception) {
            reason += $"; ending it failed: {exception.GetType().Name}: {exception.Message}";
        }

        _log($"Action {entry.Name} of state '{entry.State}' ended: {reason}");
    }
}
