using System;
using System.Collections.Generic;
using HutongGames.PlayMaker;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client;

/// <summary>
/// Lets every player in the scene enter enemies' alert ranges, and not only the local knight.
/// </summary>
/// <remarks>
/// Enemies run their machines on the scene host, so a range that only sees the host's knight makes an enemy wake,
/// attack or shield itself for that player alone. A Baldur, for example, stayed open while another player stood
/// next to it. The two actions through which machines read a range are hooked rather than the range itself: its
/// property is a one-line getter the runtime may inline, which would leave a detour on it unseen.
/// </remarks>
internal sealed class AlertReach {
    /// <summary>The colliders of the other players' bodies in this scene.</summary>
    private readonly Func<IEnumerable<Collider2D>> _bodies;

    /// <summary>The ranges another player is inside of, to log only when one is entered or left.</summary>
    private readonly HashSet<AlertRange> _reached = new();

    public AlertReach(Func<IEnumerable<Collider2D>> bodies) {
        _bodies = bodies;
    }

    public void RegisterHooks() {
        On.CheckAlertRange.OnEnter += OnCheckEnter;
        On.CheckAlertRange.OnUpdate += OnCheckUpdate;
        On.CheckAlertRangeByName.OnEnter += OnCheckByNameEnter;
        On.CheckAlertRangeByName.OnUpdate += OnCheckByNameUpdate;
    }

    public void DeregisterHooks() {
        On.CheckAlertRange.OnEnter -= OnCheckEnter;
        On.CheckAlertRange.OnUpdate -= OnCheckUpdate;
        On.CheckAlertRangeByName.OnEnter -= OnCheckByNameEnter;
        On.CheckAlertRangeByName.OnUpdate -= OnCheckByNameUpdate;
    }

    private void OnCheckEnter(On.CheckAlertRange.orig_OnEnter orig, CheckAlertRange self) {
        orig(self);
        Widen(self.storeResult, self.alertRange.Value as AlertRange, self.Owner);
    }

    private void OnCheckUpdate(On.CheckAlertRange.orig_OnUpdate orig, CheckAlertRange self) {
        orig(self);
        Widen(self.storeResult, self.alertRange.Value as AlertRange, self.Owner);
    }

    private void OnCheckByNameEnter(On.CheckAlertRangeByName.orig_OnEnter orig, CheckAlertRangeByName self) {
        orig(self);
        Widen(self.storeResult, AlertRange.Find(self.Owner, self.childName), self.Owner);
    }

    private void OnCheckByNameUpdate(On.CheckAlertRangeByName.orig_OnUpdate orig, CheckAlertRangeByName self) {
        orig(self);
        Widen(self.storeResult, AlertRange.Find(self.Owner, self.childName), self.Owner);
    }

    /// <summary>Turns the action's result true when another player's body is inside the range.</summary>
    private void Widen(FsmBool result, AlertRange range, GameObject owner) {
        if (result == null || range == null) {
            return;
        }

        var reached = AnyBodyInside(range);
        Note(range, owner, reached);
        if (reached) {
            result.Value = true;
        }
    }

    private void Note(AlertRange range, GameObject owner, bool reached) {
        // Ranges of a scene that was left are destroyed and would otherwise stay in the set.
        _reached.RemoveWhere(known => known == null);
        var changed = reached ? _reached.Add(range) : _reached.Remove(range);
        if (!changed) {
            return;
        }

        // Some enemies detach their range when they start, so the machine that reads it names the enemy.
        Logger.Info($"Alert range {range.name} of {(owner != null ? owner.name : "?")} {(reached ? "entered" : "left")} by another player");
    }

    private bool AnyBodyInside(AlertRange range) {
        var rangeColliders = range.GetComponents<Collider2D>();
        foreach (var body in _bodies()) {
            if (body == null) {
                continue;
            }

            foreach (var rangeCollider in rangeColliders) {
                if (!rangeCollider.enabled) {
                    continue;
                }

                var counts = AlertReachRule.Counts(
                    body.gameObject.activeInHierarchy,
                    body.enabled,
                    !Physics2D.GetIgnoreLayerCollision(range.gameObject.layer, body.gameObject.layer),
                    rangeCollider.Distance(body).isOverlapped
                );
                if (counts) {
                    return true;
                }
            }
        }

        return false;
    }
}
