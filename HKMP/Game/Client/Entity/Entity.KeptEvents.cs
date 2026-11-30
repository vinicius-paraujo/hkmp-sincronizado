using HutongGames.PlayMaker;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// The events this client's room sent to the original while it was kept switched off, delivered when this client
/// takes the entity over.
/// </summary>
internal partial class Entity {
    private readonly KeptEvents _keptEvents = new KeptEvents();

    /// <summary>
    /// Keeps an event sent to the switched-off original, for each of its machines it was meant for, with the state
    /// the machine has on the scene host. A machine that has not reported a state yet is still in its first one.
    /// </summary>
    /// <param name="fsmName">The machine the event was sent to, or null or empty for all of them.</param>
    /// <param name="fsmEvent">The event.</param>
    private void KeepEvent(string fsmName, FsmEvent fsmEvent) {
        for (var fsmIndex = 0; fsmIndex < _fsms.Host.Count; fsmIndex++) {
            var fsm = _fsms.Host[fsmIndex];
            if (!string.IsNullOrEmpty(fsmName) && fsm.FsmName != fsmName) {
                continue;
            }

            // A machine with no way out on that event would do nothing with it.
            if (!ReactsTo(fsm, fsmEvent.Name)) {
                continue;
            }

            var state = _fsmSnapshots[fsmIndex].CurrentState ?? fsm.Fsm.StartState;
            _keptEvents.Keep(fsmIndex, fsmEvent.Name, state);
            Logger.Info($"Entity ({Id}, {Type}) keeps '{fsmEvent.Name}' for '{fsm.FsmName}', sent while its " +
                        $"original is switched off, due in '{state}'");
        }
    }

    private static bool ReactsTo(PlayMakerFSM fsm, string eventName) {
        foreach (var transition in fsm.FsmGlobalTransitions) {
            if (transition.EventName == eventName) return true;
        }

        foreach (var state in fsm.FsmStates) {
            foreach (var transition in state.Transitions) {
                if (transition.EventName == eventName) return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Delivers the kept events that are still due, once the machines entered their states again.
    /// </summary>
    private void DeliverKeptEvents() {
        if (_keptEvents.Count == 0) {
            return;
        }

        _keptEvents.Deliver(
            fsmIndex => _fsms.Host[fsmIndex].ActiveStateName,
            (fsmIndex, eventName) => {
                var fsm = _fsms.Host[fsmIndex];
                Logger.Info($"  Entity ({Id}, {Type}) receives '{eventName}' in '{fsm.FsmName}', kept while its " +
                            "original was switched off");
                fsm.Fsm.Event(new FsmEventTarget { target = FsmEventTarget.EventTarget.Self },
                    FsmEvent.GetFsmEvent(eventName));
            },
            (fsmIndex, eventName, state) => Logger.Info(
                $"  Entity ({Id}, {Type}) leaves out '{eventName}' kept for '{_fsms.Host[fsmIndex].FsmName}': it " +
                $"was due in '{state}', the machine is in '{_fsms.Host[fsmIndex].ActiveStateName}'")
        );
    }
}
