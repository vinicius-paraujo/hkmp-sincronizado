namespace Hkmp.Game.Client.Entity;

/// <summary>
/// The velocity the entity's body had on the previous scene host, as that host reported it, so the original taken
/// over goes on moving as the entity did there.
/// </summary>
/// <remarks>
/// The original kept the velocity it had when this client last ran it, which can be long gone: False Knight kept
/// falling through the floor it broke. A still original stops what the previous host had in motion instead: an
/// Aspid Mother pushed toward its arena by the arena's own message stops outside it. A velocity guessed from the
/// received positions missed what a state sets once on entering: a handover in the first frames of Hornet's dash saw
/// too few positions, the body stood still in the air, and the dash, which ends only at a wall, never ended. The
/// previous host sends the velocity and the position only when they change, so no news for
/// <see cref="StillAfter"/> means the host stopped and the entity is taken as still.
/// </remarks>
internal sealed class HandoverVelocity {
    /// <summary>How long without any news from the scene host means the entity stopped moving, in seconds.</summary>
    public const float StillAfter = 0.25f;

    private (float x, float y)? _velocity;
    private float _lastNews = -1f;

    /// <summary>Records that a position of the entity was received at the given time.</summary>
    public void Moved(float time) => _lastNews = time;

    /// <summary>Records the velocity the scene host reported at the given time.</summary>
    public void Reported(float x, float y, float time) {
        _velocity = (x, y);
        _lastNews = time;
    }

    /// <summary>Forgets what was received, as when this client starts running the entity itself.</summary>
    public void Clear() {
        _velocity = null;
        _lastNews = -1f;
    }

    /// <summary>The velocity the entity had at the given time, or zero when it is unknown or the entity stood still.</summary>
    public (float x, float y) At(float now) =>
        _velocity.HasValue && now - _lastNews <= StillAfter ? _velocity.Value : (0f, 0f);

    /// <summary>Why <see cref="At"/> gives what it gives at the given time, for the log of a handover.</summary>
    public string Why(float now) {
        if (!_velocity.HasValue) return "no velocity received";
        var age = now - _lastNews;
        return age > StillAfter
            ? System.FormattableString.Invariant($"no news for {age:0.00} s, taken as still")
            : System.FormattableString.Invariant($"reported by the previous host, the last news {age:0.00} s old");
    }
}
