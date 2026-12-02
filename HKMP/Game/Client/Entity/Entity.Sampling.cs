using System.Linq;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Samples, once a second, how an enemy looks on this client: on the scene host what its original does, on the
/// others what the replica shows and which states the host last sent. Read side by side, the logs of two players
/// show a divergence too short or too small for any warning, such as a body that hangs in the air between handovers.
/// A sample is logged only when it differs from the last one logged, so an enemy that waits does not bury the rest.
/// </summary>
internal partial class Entity {
    /// <summary>How often an enemy is sampled, in seconds.</summary>
    private const float SampleInterval = 1f;

    private float _nextSampleAt;

    private readonly SampleChange _sampleChange = new();

    /// <summary>Logs a sample of this enemy when one is due and it changed since the last one logged.</summary>
    private void Sample() {
        if (!_model.ResumesAtHandover || Time.unscaledTime < _nextSampleAt) {
            return;
        }

        var body = IsHost ? Object.Host : Object.Client;
        // Only enemies, which have health, are sampled; the room's other objects would bury them in the log.
        if (body == null || !body.activeInHierarchy || Object.Host == null
            || Object.Host.GetComponent<HealthManager>() == null) {
            return;
        }

        _nextSampleAt = Time.unscaledTime + SampleInterval;

        var rigidbody = body.GetComponent<Rigidbody2D>();
        var velocity = rigidbody != null ? rigidbody.velocity : Vector2.zero;
        var motion = rigidbody != null ? $", velocity {rigidbody.velocity}, gravity {rigidbody.gravityScale}" : "";
        var animator = IsHost ? _animator.Host : _animator.Client;
        var clip = animator != null && animator.CurrentClip != null ? animator.CurrentClip.name : "none";
        var states = IsHost
            ? string.Join(", ", _fsms.Host.Select(fsm => $"{fsm.Fsm.Name}={fsm.ActiveStateName}").ToArray())
            : string.Join(", ", _fsms.Host.Select((fsm, i) => $"{fsm.Fsm.Name}={_fsmSnapshots[i].CurrentState}").ToArray());

        var role = IsHost ? "host" : "replica";
        var gravity = rigidbody != null ? rigidbody.gravityScale.ToString() : "none";
        var position = (Vector2) body.transform.position;
        if (!_sampleChange.Differs(position.x, position.y, velocity.x, velocity.y, $"{role}|{gravity}|{clip}|{states}")) {
            return;
        }

        Logger.Info($"Sample ({Id}, {Type}) as {role}: at {position}" +
                    $"{motion}, clip '{clip}', {(IsHost ? "states" : "host states")} {states}");
    }

    /// <summary>Whether the first frame this client runs the original after taking it over is still to be logged.</summary>
    private bool _reportsFirstHostFrame;

    /// <summary>
    /// Logs the body as the first frame after a takeover finds it. The handover logs what it set; anything that
    /// changes the body between the handover and this frame shows here.
    /// </summary>
    private void ReportFirstHostFrame() {
        if (!_reportsFirstHostFrame) return;
        _reportsFirstHostFrame = false;

        var rigidbody = Object.Host.GetComponent<Rigidbody2D>();
        if (rigidbody == null) return;

        Logger.Info($"  Entity ({Id}, {Type}) first frame as host: at {(Vector2) Object.Host.transform.position}, " +
                    $"velocity {rigidbody.velocity}, gravity {rigidbody.gravityScale}, {rigidbody.bodyType}, {BodySwitches(Object.Host)}");
    }

    /// <summary>Whether the body's collider and renderer are on, for the log.</summary>
    private static string BodySwitches(GameObject body) {
        var collider = body.GetComponent<Collider2D>();
        var renderer = body.GetComponent<MeshRenderer>();
        return $"collider {(collider == null ? "none" : collider.enabled.ToString())}, " +
               $"renderer {(renderer == null ? "none" : renderer.enabled.ToString())}";
    }
}
