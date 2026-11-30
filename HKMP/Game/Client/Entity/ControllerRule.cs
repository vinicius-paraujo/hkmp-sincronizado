using System.Collections.Generic;
using System.Linq;
using Hkmp.Util;
using HutongGames.PlayMaker;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Recognizes objects that are no entity but whose machines act on one, such as an arena's summoner, which moves its
/// enemy into the arena, switches it on and alerts it.
/// </summary>
/// <remarks>
/// Such a machine runs by itself on every player, and what starts it, such as an arena sending a summon, only
/// reaches the scene host. When the role changes in the middle of the sequence, the previous host finishes it alone
/// and the new host never starts it: the enemy is never brought in and its arena never ends. As an entity its
/// machine travels with the role like any other. It is recognized by what it does rather than by name, since every
/// arena names its summoners differently: it holds an entity as a direct child. The machine that names that entity
/// in a variable is the one that travels.
/// </remarks>
internal static class ControllerRule {
    /// <summary>Every controller among the given objects, with the name of the machine that acts on the entity.</summary>
    public static IEnumerable<(GameObject controller, string fsm)> Find(IEnumerable<PlayMakerFSM> machines) {
        foreach (var group in machines.GroupBy(machine => machine.gameObject)) {
            var obj = group.Key;
            var holdsEntity = obj.GetChildren().Any(RegisteredEntities.IsEntity);
            var naming = group.FirstOrDefault(machine => machine.FsmVariables.GameObjectVariables
                .Any(variable => variable.Value != null && variable.Value != obj && RegisteredEntities.IsEntity(variable.Value)));
            if (!ControllerDecision.IsController(RegisteredEntities.IsEntity(obj), true, holdsEntity)) continue;
            yield return (obj, (naming ?? group.First()).Fsm.Name);
        }
    }
}
