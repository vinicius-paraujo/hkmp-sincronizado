using System.Collections.Generic;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Estimates how fast an entity moved on the previous scene host from the positions this client received lately,
/// so the original taken over goes on moving as the entity did there.
/// </summary>
/// <remarks>
/// The original kept the velocity it had when this client last ran it, which can be long gone: False Knight kept
/// falling through the floor it broke. A still original stops what the previous host had in motion instead: an
/// Aspid Mother pushed toward its arena by the arena's own message stops outside it. Positions arrive in bunches,
/// several in one frame, so two of them alone can describe an absurd speed; the estimate spans at least
/// <see cref="ShortestSpan"/> of the positions of the last <see cref="Window"/>. The previous host only sends
/// positions that changed, so a last position older than <see cref="StillAfter"/> means the entity stood still.
/// </remarks>
internal sealed class HandoverVelocity {
    /// <summary>How long without a new position means the entity stopped moving, in seconds.</summary>
    public const float StillAfter = 0.25f;

    /// <summary>How far back the positions used for the estimate go, in seconds.</summary>
    public const float Window = 0.4f;

    /// <summary>The shortest time the positions used must span, in seconds.</summary>
    public const float ShortestSpan = 0.1f;

    private readonly Queue<(float x, float y, float time)> _received = new Queue<(float x, float y, float time)>();
    private (float x, float y, float time) _last = (0f, 0f, -1f);

    /// <summary>Records a position received from the scene host at the given time.</summary>
    public void Received(float x, float y, float time) {
        _last = (x, y, time);
        _received.Enqueue(_last);
        while (_received.Count > 0 && time - _received.Peek().time > Window) _received.Dequeue();
    }

    /// <summary>Forgets every position, as when this client starts running the entity itself.</summary>
    public void Clear() {
        _received.Clear();
        _last = (0f, 0f, -1f);
    }

    /// <summary>The velocity the entity had at the given time, or zero when it is unknown or the entity stood still.</summary>
    public (float x, float y) At(float now) {
        if (_last.time < 0f || now - _last.time > StillAfter || _received.Count < 2) return (0f, 0f);
        var first = _received.Peek();
        var span = _last.time - first.time;
        if (span < ShortestSpan) return (0f, 0f);
        return ((_last.x - first.x) / span, (_last.y - first.y) / span);
    }
}
