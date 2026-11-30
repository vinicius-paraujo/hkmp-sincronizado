namespace Hkmp.Game.Client.Entity;

/// <summary>
/// An entity that every player simulates, each with authority over its own copy. What the scene host sends arrives
/// late, so it never overrides a copy that is already under way here: a handover leaves its place, its body and its
/// running machines alone.
/// </summary>
internal sealed class LocalModel : EntityModel {
    public override bool HasReplica => false;
    public override bool KeepsOriginalOn => true;
    public override bool AppliesReceivedMachineValues => false;
    public override bool ResumesAtHandover => false;
    public override bool TracksLeftStart => true;
}
