using System.Collections.Generic;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Reports a local entity whose machines differ from the scene host's copy for longer than a report can be late.
/// Nothing is corrected: the report shows when what moves a local machine did not reach every player.
/// </summary>
internal partial class Entity {
    private LocalDivergence[] _divergences;

    /// <summary>Compares each machine of a local entity with the host's last report, once per frame.</summary>
    private void WatchLocalDivergence() {
        if (!_model.TracksLeftStart || _role != _replica || Object.Host == null) {
            return;
        }

        _divergences ??= CreateDivergences();
        for (var fsmIndex = 0; fsmIndex < _fsms.Host.Count; fsmIndex++) {
            var snapshot = _fsmSnapshots[fsmIndex];
            if (string.IsNullOrEmpty(snapshot.CurrentState)) {
                continue;
            }

            var fsm = _fsms.Host[fsmIndex];
            var difference = Difference(fsm, snapshot);
            switch (_divergences[fsmIndex].Check(difference != null, Time.unscaledTime)) {
                case LocalDivergence.Outcome.Started:
                    Logger.Warn($"Entity ({Id}, {Type}) '{fsm.Fsm.Name}' differs from the scene host for over " +
                                $"{LocalDivergence.Tolerance} s: {difference}");
                    break;
                case LocalDivergence.Outcome.Ended:
                    Logger.Info($"Entity ({Id}, {Type}) '{fsm.Fsm.Name}' agrees with the scene host again");
                    break;
            }
        }
    }

    private LocalDivergence[] CreateDivergences() {
        var divergences = new LocalDivergence[_fsms.Host.Count];
        for (var i = 0; i < divergences.Length; i++) {
            divergences[i] = new LocalDivergence();
        }

        return divergences;
    }

    /// <summary>
    /// What differs between the machine here and the host's report: the state and the whole-number variables, such
    /// as an arena's count of enemies. Decimal values change every frame with timers and are left out.
    /// </summary>
    private static string Difference(PlayMakerFSM fsm, FsmSnapshot snapshot) {
        var parts = new List<string>();
        if (fsm.ActiveStateName != snapshot.CurrentState) {
            parts.Add($"state '{fsm.ActiveStateName}' here, '{snapshot.CurrentState}' on the host");
        }

        var ints = fsm.FsmVariables.IntVariables;
        for (var i = 0; i < ints.Length && i < snapshot.Ints.Length; i++) {
            if (ints[i].Value != snapshot.Ints[i]) {
                parts.Add($"'{ints[i].Name}' {ints[i].Value} here, {snapshot.Ints[i]} on the host");
            }
        }

        return parts.Count == 0 ? null : string.Join("; ", parts.ToArray());
    }
}
