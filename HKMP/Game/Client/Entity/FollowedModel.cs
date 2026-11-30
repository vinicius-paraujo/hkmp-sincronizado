namespace Hkmp.Game.Client.Entity;

/// <summary>
/// An entity that only the scene host simulates. The other players keep the original off and show the replica, which
/// applies what the host sends; a new host takes the entity over from what the previous one last sent, since the
/// original was off here and only the previous host knows where it is.
/// </summary>
internal sealed class FollowedModel : EntityModel {
    public override bool HasReplica => true;
    public override bool KeepsOriginalOn => false;
    public override bool AppliesReceivedMachineValues => true;
    public override bool ResumesAtHandover => true;
    public override bool TracksLeftStart => false;
}
