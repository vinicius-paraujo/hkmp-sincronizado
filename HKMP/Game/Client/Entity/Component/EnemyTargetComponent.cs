using System.Collections.Generic;
using System.Linq;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using HutongGames.PlayMaker;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Entity.Component;

/// <inheritdoc />
/// This component carries the player an enemy is chasing to the clients that follow it.
/// <remarks>
/// The mod that chooses targets keeps the chosen knight in a machine variable with a fixed name. References to
/// objects cannot be sent, so the knight travels as its player's username. A client that takes the enemy over puts
/// that knight back in the variable, and the enemy keeps chasing the same player instead of choosing again from
/// scratch.
/// </remarks>
internal class EnemyTargetComponent : EntityComponent {
    /// <summary>
    /// The name of the machine variable that holds the chosen knight.
    /// </summary>
    public const string VariableName = "Sincroniza Target";

    /// <summary>
    /// How often, in seconds, the scene host looks for a new target.
    /// </summary>
    private const float Interval = 0.2f;

    private readonly List<PlayMakerFSM> _machines;

    /// <summary>
    /// The last target sent, or received from the scene host.
    /// </summary>
    private string _target;

    private float _nextCheck;

    public EnemyTargetComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject
    ) : base(netClient, entityId, gameObject) {
        _machines = gameObject.Host.GetComponents<PlayMakerFSM>().ToList();
        MonoBehaviourUtil.Instance.OnUpdateEvent += OnUpdate;
    }

    /// <inheritdoc />
    public override bool IsControlled {
        get => base.IsControlled;
        set {
            var takenOver = base.IsControlled && !value;
            base.IsControlled = value;
            if (takenOver) {
                ResumeTarget();
            }
        }
    }

    private void OnUpdate() {
        if (IsControlled || GameObject.Host == null || Time.unscaledTime < _nextCheck) {
            return;
        }

        _nextCheck = Time.unscaledTime + Interval;

        var target = _machines
            .Where(machine => machine != null)
            .Select(machine => machine.FsmVariables.FindFsmGameObject(VariableName)?.Value)
            .Select(KnightNames.NameOf)
            .FirstOrDefault(name => name != null);
        if (target == null || target == _target) {
            return;
        }

        _target = target;
        var data = new EntityNetworkData {
            Type = EntityComponentType.EnemyTarget
        };
        data.Packet.Write(target);
        SendData(data);
    }

    /// <summary>
    /// Puts the previous scene host's target in the machines of the original that aim through the variable, before
    /// they choose again.
    /// </summary>
    /// <remarks>
    /// Only machines that already hold the variable aim through it. Giving it to the others, such as a machine that
    /// only relays messages, would leave there a target that nothing ever changes, and the scene host would keep
    /// sending it.
    /// </remarks>
    private void ResumeTarget() {
        var knight = KnightNames.KnightOf(_target);
        if (knight == null) {
            return;
        }

        foreach (var machine in _machines.Where(machine => machine != null)) {
            var variable = machine.FsmVariables.FindFsmGameObject(VariableName);
            if (variable != null) {
                variable.Value = knight;
            }
        }

        Logger.Info($"  Target of {GameObject.Host.name} resumed on {_target}");
    }

    /// <inheritdoc />
    public override void InitializeHost() {
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (!IsControlled) {
            return;
        }

        _target = data.Packet.ReadString();
    }

    /// <inheritdoc />
    public override void Destroy() {
        MonoBehaviourUtil.Instance.OnUpdateEvent -= OnUpdate;
    }
}
