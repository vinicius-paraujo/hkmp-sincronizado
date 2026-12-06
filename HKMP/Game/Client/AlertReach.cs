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
        On.CheckCanSeeHero.OnEnter += OnSeeEnter;
        On.CheckCanSeeHero.OnUpdate += OnSeeUpdate;
        On.GetCanSeeHero.OnEnter += OnGetSeeEnter;
        On.GetCanSeeHero.OnUpdate += OnGetSeeUpdate;
    }

    public void DeregisterHooks() {
        On.CheckAlertRange.OnEnter -= OnCheckEnter;
        On.CheckAlertRange.OnUpdate -= OnCheckUpdate;
        On.CheckAlertRangeByName.OnEnter -= OnCheckByNameEnter;
        On.CheckAlertRangeByName.OnUpdate -= OnCheckByNameUpdate;
        On.CheckCanSeeHero.OnEnter -= OnSeeEnter;
        On.CheckCanSeeHero.OnUpdate -= OnSeeUpdate;
        On.GetCanSeeHero.OnEnter -= OnGetSeeEnter;
        On.GetCanSeeHero.OnUpdate -= OnGetSeeUpdate;
    }

    private void OnSeeEnter(On.CheckCanSeeHero.orig_OnEnter orig, CheckCanSeeHero self) {
        orig(self);
        WidenSight(self.storeResult, self.Owner == null ? null : self.Owner.GetComponent<LineOfSightDetector>());
    }

    private void OnSeeUpdate(On.CheckCanSeeHero.orig_OnUpdate orig, CheckCanSeeHero self) {
        orig(self);
        WidenSight(self.storeResult, self.Owner == null ? null : self.Owner.GetComponent<LineOfSightDetector>());
    }

    private void OnGetSeeEnter(On.GetCanSeeHero.orig_OnEnter orig, GetCanSeeHero self) {
        orig(self);
        WidenSight(self.storeResult, self.lineOfSightDetector.Value as LineOfSightDetector);
    }

    private void OnGetSeeUpdate(On.GetCanSeeHero.orig_OnUpdate orig, GetCanSeeHero self) {
        orig(self);
        WidenSight(self.storeResult, self.lineOfSightDetector.Value as LineOfSightDetector);
    }

    /// <summary>
    /// Turns the action's result true when the enemy sees another player. The game's detector looks only at the
    /// local knight: a Squit, which wakes only when a player is both in its range and in sight, stayed asleep for
    /// everyone but the scene host. The same test is made here for the other bodies: inside one of the detector's
    /// ranges, if it has any, and with no terrain between the enemy and the body.
    /// </summary>
    private void WidenSight(FsmBool result, LineOfSightDetector detector) {
        if (result == null || result.Value || detector == null) {
            return;
        }

        var ranges = SightRanges.GetValue(detector) as AlertRange[] ?? Array.Empty<AlertRange>();
        Vector2 from = detector.transform.position;
        foreach (var body in _bodies()) {
            if (body == null || !body.enabled || !body.gameObject.activeInHierarchy) {
                continue;
            }

            if (ranges.Length != 0 && !InsideAny(ranges, body)) {
                continue;
            }

            Vector2 to = body.transform.position;
            var line = to - from;
            if (!Physics2D.Raycast(from, line.normalized, line.magnitude, TerrainMask)) {
                result.Value = true;
                return;
            }
        }
    }

    private const int TerrainMask = 256;

    private static readonly System.Reflection.FieldInfo SightRanges = typeof(LineOfSightDetector).GetField(
        "alertRanges", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
    );

    private static bool InsideAny(AlertRange[] ranges, Collider2D body) {
        foreach (var range in ranges) {
            if (range == null) {
                continue;
            }

            foreach (var rangeCollider in range.GetComponents<Collider2D>()) {
                if (rangeCollider.enabled && rangeCollider.Distance(body).isOverlapped) {
                    return true;
                }
            }
        }

        return false;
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
