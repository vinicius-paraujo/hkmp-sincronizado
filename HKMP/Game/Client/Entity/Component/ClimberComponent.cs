using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using UnityEngine;

namespace Hkmp.Game.Client.Entity.Component;

/// <inheritdoc />
/// This component manages the climber behaviour of the entity.
/// <remarks>
/// The replica follows the positions of the scene host, so its own climber must not walk it. The original's walk,
/// which ends whenever the original is switched off, is begun again by <see cref="StartedRoutines"/> when this
/// client takes the room over.
/// </remarks>
internal class ClimberComponent : EntityComponent {
    /// <summary>
    /// The <see cref="Climber"/> unity component of the replica.
    /// </summary>
    private readonly Climber _climber;

    public ClimberComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject,
        Climber climber
    ) : base(netClient, entityId, gameObject) {
        _climber = climber;
        _climber.enabled = false;
    }

    /// <inheritdoc />
    public override bool IsControlled {
        get => base.IsControlled;
        set {
            base.IsControlled = value;
            if (_climber != null) {
                _climber.enabled = !value;
            }
        }
    }

    /// <inheritdoc />
    public override void InitializeHost() {
        if (_climber != null) {
            _climber.enabled = true;
        }
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
    }

    /// <inheritdoc />
    public override void Destroy() {
    }
}
