using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Taking over an entity that runs on every player. Its original already runs here and its own state is the true one,
/// so the handover only makes this client its host and lets each machine that never started here catch up.
/// </summary>
internal partial class Entity {
    /// <summary>For each machine, whether it ever left its first state on this client.</summary>
    private bool[] _leftStartHere;

    /// <summary>For each machine, whether it catches up with the previous host at the handover under way.</summary>
    private bool[] _catchesUp;

    /// <summary>Notes each machine of a local entity that left its first state, once per frame.</summary>
    private void TrackLeftStart() {
        if (!_model.TracksLeftStart || Object.Host == null) {
            return;
        }

        _leftStartHere ??= new bool[_fsms.Host.Count];
        for (var fsmIndex = 0; fsmIndex < _fsms.Host.Count; fsmIndex++) {
            if (_leftStartHere[fsmIndex]) {
                continue;
            }

            var fsm = _fsms.Host[fsmIndex];
            var state = fsm.ActiveStateName;
            _leftStartHere[fsmIndex] = !string.IsNullOrEmpty(state) && state != fsm.Fsm.StartState;
        }
    }

    /// <summary>
    /// The first phase of taking over a local entity: this client becomes its host, and each machine that never
    /// started here takes the previous host's values. The place, the body and the running machines stay as they are.
    /// </summary>
    private void PrepareCatchUp() {
        _catchesUp = new bool[_fsms.Host.Count];
        if (Object.Host == null) {
            SwitchRole(host: true);
            foreach (var component in _components.Values) {
                component.IsControlled = false;
            }

            return;
        }

        AdoptHostRole();
        for (var fsmIndex = 0; fsmIndex < _fsms.Host.Count; fsmIndex++) {
            var fsm = _fsms.Host[fsmIndex];
            var hostState = _fsmSnapshots[fsmIndex].CurrentState;
            _catchesUp[fsmIndex] = HandoverCatchUp.Needed(_leftStartHere != null && _leftStartHere[fsmIndex],
                hostState, fsm.ActiveStateName);
            if (!_catchesUp[fsmIndex]) {
                Logger.Info($"  Entity ({Id}, {Type}) '{fsm.Fsm.Name}' keeps its own state '{fsm.ActiveStateName}'");
                continue;
            }

            Logger.Info($"  Entity ({Id}, {Type}) '{fsm.Fsm.Name}' never started here; it catches up in '{hostState}'");
            RestoreSnapshot(fsm, fsmIndex);
        }

        _awaitsReentry = true;
    }

    /// <summary>
    /// The second phase of taking over a local entity: each machine that took the previous host's values enters its
    /// state, once every entity of the room is ready.
    /// </summary>
    private void CatchUp() {
        for (var fsmIndex = 0; fsmIndex < _fsms.Host.Count; fsmIndex++) {
            if (_catchesUp[fsmIndex]) {
                Reenter(_fsms.Host[fsmIndex], fsmIndex);
            }
        }
    }
}
