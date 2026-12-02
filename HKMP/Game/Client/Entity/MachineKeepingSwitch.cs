using System.Linq;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Switches an original on or off at a handover without its machines starting over.
/// </summary>
/// <remarks>
/// PlayMaker forgets a machine's state when its object is switched off and enters the first state again when it is
/// switched on. That first state ran again at every handover: Markoth's 'Shield Attack' made one more shield each
/// time this client took him over. The handover sets every machine in its state itself, so the switch must leave
/// them where they are.
/// </remarks>
internal static class MachineKeepingSwitch {
    public static void SetActive(GameObject obj, bool active) {
        var machines = obj.GetComponentsInChildren<PlayMakerFSM>(true)
            .Where(machine => machine.Fsm != null)
            .ToList();
        var restarts = machines.Select(machine => machine.Fsm.RestartOnEnable).ToList();
        foreach (var machine in machines) machine.Fsm.RestartOnEnable = false;
        if (!active) HeroRelease.From(obj);
        try {
            obj.SetActive(active);
        } finally {
            for (var i = 0; i < machines.Count; i++) machines[i].Fsm.RestartOnEnable = restarts[i];
        }
    }
}
