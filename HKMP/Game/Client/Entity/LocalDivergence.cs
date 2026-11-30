namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Watches one machine of a local entity for differing from the scene host's copy. Every player runs its own copy
/// and nothing corrects one that drifts, so a lasting difference is reported. What the host sends arrives late, so a
/// difference only counts once it lasts longer than the delay a report can have.
/// </summary>
internal sealed class LocalDivergence {
    /// <summary>How long, in seconds, a difference must last before it counts.</summary>
    public const float Tolerance = 2f;

    /// <summary>What a check found.</summary>
    public enum Outcome {
        /// <summary>Nothing new to report.</summary>
        None,
        /// <summary>The copies have differed for longer than the tolerance.</summary>
        Started,
        /// <summary>The copies agree again after a reported difference.</summary>
        Ended
    }

    private float _since = -1f;
    private bool _reported;

    /// <summary>Takes this frame's comparison and says whether a difference started or ended.</summary>
    /// <param name="differs">Whether this player's copy differs from the host's last report.</param>
    /// <param name="now">The current time, in seconds.</param>
    public Outcome Check(bool differs, float now) {
        if (!differs) {
            _since = -1f;
            if (!_reported) return Outcome.None;
            _reported = false;
            return Outcome.Ended;
        }

        if (_since < 0f) _since = now;
        if (_reported || now - _since < Tolerance) return Outcome.None;
        _reported = true;
        return Outcome.Started;
    }
}
