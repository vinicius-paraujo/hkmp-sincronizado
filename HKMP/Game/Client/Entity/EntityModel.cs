namespace Hkmp.Game.Client.Entity;

/// <summary>
/// What being the scene host means for an entity. Every role and every step of a handover asks the model instead of
/// the entity type, so an entity is never handled as if it belonged to the other model.
/// </summary>
internal abstract class EntityModel {
    /// <summary>Runs only on the scene host; the other players show a replica of what it sends.</summary>
    public static readonly EntityModel Followed = new FollowedModel();

    /// <summary>Runs on every player, each with authority over its own copy.</summary>
    public static readonly EntityModel Local = new LocalModel();

    /// <summary>
    /// The model of an entity type. Arena controllers and controllers hold or create followed entities, so a replica
    /// of them would duplicate those entities; what moves them reaches every player through the followed entities.
    /// </summary>
    public static EntityModel Of(EntityType type) =>
        type == EntityType.BattleScene || type == EntityType.Controller ? Local : Followed;

    /// <summary>Whether the entity gets a copy of its object that shows it on players that are not the host.</summary>
    public abstract bool HasReplica { get; }

    /// <summary>Whether the original stays switched on while another player is the scene host.</summary>
    public abstract bool KeepsOriginalOn { get; }

    /// <summary>
    /// Whether the machine values the scene host sends are written into this player's machines, rather than only
    /// into the snapshot kept for a handover.
    /// </summary>
    public abstract bool AppliesReceivedMachineValues { get; }

    /// <summary>
    /// Whether a handover resumes the entity from what the previous host sent: its place, its body and every machine.
    /// Otherwise the entity already runs here, and only its machines that never started catch up.
    /// </summary>
    public abstract bool ResumesAtHandover { get; }

    /// <summary>Whether each machine is watched for leaving its first state on this player.</summary>
    public abstract bool TracksLeftStart { get; }
}
