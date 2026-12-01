namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Keeps the loose parts of an entity's objects shown only for the object that stands in for it on this copy.
/// </summary>
internal partial class Entity {
    /// <summary>The loose parts of the original and of the replica; null until both objects exist.</summary>
    private HostClientPair<LooseParts> _looseParts;

    /// <summary>Remembers the parts both objects were declared with, before any machine is prepared.</summary>
    private void RememberLooseParts() {
        _looseParts = new HostClientPair<LooseParts> {
            Host = new LooseParts(Object.Host),
            Client = Object.Client == null ? null : new LooseParts(Object.Client)
        };
        _selfDetachingParts = new HostClientPair<SelfDetachingParts> {
            Host = new SelfDetachingParts(Object.Host),
            Client = Object.Client == null ? null : new SelfDetachingParts(Object.Client)
        };
    }

    /// <summary>The parts of the original and of the replica that take themselves out of their body.</summary>
    private HostClientPair<SelfDetachingParts> _selfDetachingParts;

    /// <summary>Keeps the parts that left a body as it started where the room placed them.</summary>
    private void SettleSelfDetachingParts() {
        if (_selfDetachingParts == null) return;
        _selfDetachingParts.Host?.Settle($"({Id}, {Type})");
        _selfDetachingParts.Client?.Settle($"({Id}, {Type})");
    }

    /// <summary>Shows the loose parts of the object that now stands in for the entity, and hides the other's.</summary>
    private void ShowLooseParts() {
        if (_looseParts == null) return;
        var shown = LoosePartsRule.Shown(_role == _host, _isSceneHostDetermined, _model.KeepsOriginalOn);
        if (!shown.HasValue) return;

        _looseParts.Host?.Show(shown.Value.Original, $"({Id}, {Type})");
        _looseParts.Client?.Show(shown.Value.Replica, $"({Id}, {Type})");
    }
}
