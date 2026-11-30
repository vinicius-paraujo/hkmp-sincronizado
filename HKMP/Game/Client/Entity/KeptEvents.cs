using System;
using System.Collections.Generic;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// The events this client's machines sent to an original kept switched off, which the game drops since a switched-off
/// machine receives nothing. An arena's summoner alerts its enemy that way, at its own moment on every player.
/// </summary>
/// <remarks>
/// An event is kept with the state its machine had on the scene host when it was sent. Once the host reports that
/// the machine changed state, the event is no longer due, since the host's own course went on without it.
/// When this client takes the entity over, each event still due is delivered if the machine is in that state again.
/// </remarks>
internal sealed class KeptEvents {
    private readonly List<Entry> _entries = new List<Entry>();

    /// <summary>How many events are kept.</summary>
    public int Count => _entries.Count;

    /// <summary>Keeps an event sent to a machine of the switched-off original.</summary>
    /// <param name="machine">The index of the machine.</param>
    /// <param name="eventName">The event's name.</param>
    /// <param name="state">The machine's state on the scene host when the event was sent.</param>
    public void Keep(int machine, string eventName, string state) =>
        _entries.Add(new Entry(machine, eventName, state));

    /// <summary>Drops the events of a machine whose state the scene host changed.</summary>
    public void Forget(int machine) => _entries.RemoveAll(entry => entry.Machine == machine);

    /// <summary>Drops every kept event.</summary>
    public void Clear() => _entries.Clear();

    /// <summary>
    /// Delivers the kept events in the order they were sent, each only if its machine is in the state it had when
    /// the event was sent, and drops all of them afterwards. The state is read again before each event, since an
    /// event delivered before can move the machine on.
    /// </summary>
    /// <param name="stateNow">The current state of a machine, by index.</param>
    /// <param name="deliver">Delivers an event to a machine.</param>
    /// <param name="skip">Reports an event left out, with the state it was due in.</param>
    public void Deliver(Func<int, string> stateNow, Action<int, string> deliver, Action<int, string, string> skip) {
        var entries = _entries.ToArray();
        _entries.Clear();
        foreach (var entry in entries) {
            if (stateNow(entry.Machine) == entry.State) {
                deliver(entry.Machine, entry.EventName);
            } else {
                skip(entry.Machine, entry.EventName, entry.State);
            }
        }
    }

    private readonly struct Entry {
        public readonly int Machine;
        public readonly string EventName;
        public readonly string State;

        public Entry(int machine, string eventName, string state) {
            Machine = machine;
            EventName = eventName;
            State = state;
        }
    }
}
